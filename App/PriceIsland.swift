import SwiftUI
import ActivityKit

@main
struct PriceIslandApp: App {
    @UIApplicationDelegateAdaptor(RefreshDelegate.self) var delegate
    var body: some Scene { WindowGroup { Home() } }
}

struct Home: View {
    @Environment(\.scenePhase) var phase
    @AppStorage("coin") var focus = "BTC"
    @AppStorage("futures") var futures = false
    @AppStorage("seconds") var seconds = 10
    @ObservedObject private var audio = Listening.shared
    @State var quote: Quote?
    @State var warning = ""
    @State var active = false
    @State var working = false
    @AppStorage("lastSource") var source = ""
    @AppStorage("lastEvent") var event = 0.0
    @AppStorage("systemWake") var systemWake = 0.0
    @AppStorage("fetchResult") var fetchResult = ""
    @State var backgroundAllowed = true

    var island: Activity<QuoteIsland>? {
        Prices.current
    }
    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 22) {
                    HStack {
                        Text("BINANCE  /  USDT").font(.caption.bold()).foregroundStyle(.yellow)
                        Spacer()
                        if let q = quote { Text(q.time, style: .time).font(.caption).foregroundStyle(.secondary) }
                    }
                    HStack {
                        Text(focus).foregroundStyle(futures ? Color.orange : Color.mint).bold()
                        Spacer()
                        Text(quote?.mainPrice ?? "—").font(.title2.bold()).monospacedDigit()
                    }.padding(.horizontal, 26).frame(height: 58).background(.black, in: Capsule())
                    Picker("市场",selection: $futures) {
                        Text("现货").tag(false)
                        Text("USDT 永续").tag(true)
                    }.pickerStyle(.segmented)
                    VStack(spacing: 0) {
                        ForEach(["BTC","ETH"],id: \.self) { coin in
                            Button {
                                focus = coin
                            } label: {
                                HStack {
                                    Image(systemName: focus == coin ? "checkmark.circle.fill" : "circle").foregroundStyle(.mint)
                                    Text(coin).bold()
                                    Spacer()
                                    Text((coin == "BTC" ? quote?.btc : quote?.eth) ?? "—").monospacedDigit()
                                }.padding(18).contentShape(Rectangle())
                            }.buttonStyle(.plain)
                        }
                    }.background(.white.opacity(0.07),in: RoundedRectangle(cornerRadius: 20))
                    HStack {
                        Text("刷新间隔")
                        Spacer()
                        Picker("间隔",selection: $seconds) {
                            ForEach([5,10,30],id: \.self) { n in Text("\(n) 秒").tag(n) }
                        }.pickerStyle(.segmented).frame(width: 196)
                    }
                    Button {
                        working = true
                        Task { await toggle(); working = false }
                    } label: {
                        Text(active ? "结束实时活动" : "显示到灵动岛").bold().foregroundStyle(.black)
                            .frame(maxWidth:.infinity).padding().background(.mint,in:Capsule())
                    }.disabled(working)
                    ListeningControls(audio: audio, active: active)
                    if !warning.isEmpty { Text(warning).foregroundStyle(.orange) }
                    VStack(alignment: .leading, spacing: 9) {
                        Text("系统后台刷新 · 备用").font(.headline)
                        Text(backgroundAllowed ? "未开启听盘时，由 iOS 安排，间隔不固定。" : "后台刷新不可用，请检查系统设置和低电量模式。")
                        if systemWake > 0 {
                            Text("上次系统唤醒 · " + Date(timeIntervalSince1970: systemWake).formatted(.dateTime.month().day().hour().minute().second()) + " · " + fetchResult)
                        } else {
                            Text("尚未收到系统后台唤醒")
                        }
                        if event > 0 {
                            Text("上次额外刷新 · " + source + " · " + Date(timeIntervalSince1970: event).formatted(.dateTime.month().day().hour().minute().second()))
                        }
                        Text("超过 45 秒，灰色数字和「旧」表示上次报价。长按灵动岛点刷新，或将「刷新行情岛」添加到快捷指令自动化。")
                        Text("绿色币种代表现货，橙色代表永续。")
                    }.font(.footnote).foregroundStyle(.secondary)
                }.padding(20)
            }.background(Color(white:0.075)).navigationTitle("行情岛")
        }
        .preferredColorScheme(.dark)
        .disabled(working)
        .onChange(of: phase, initial: true) { _, newPhase in
            if newPhase == .background {
                if audio.enabled { audio.enterBackground(seconds: seconds, focus: focus, futures: futures) }
                else { ExitRefresh.shared.start() }
            }
            if newPhase == .active {
                audio.foreground()
                ExitRefresh.shared.cancel()
                active = island != nil
                backgroundAllowed = UIApplication.shared.backgroundRefreshStatus == .available
                if active { RefreshDelegate.schedule() }
            }
        }
        .task(id: "\(focus)-\(futures)-\(seconds)-\(phase == .active)") {
            guard phase == .active else { return }
            if quote?.focus != focus || quote?.futures != futures { quote = nil }
            while !Task.isCancelled {
                let q = await Prices.load(focus,futures)
                guard !Task.isCancelled else { return }
                quote = q
                active = island != nil
                warning = q.mainPrice == "—" ? "报价暂不可用，请检查币安接口连接。" : ""
                if let a = island, a.content.state.time <= q.time {
                    let old = a.content.state
                    if q.mainPrice != "—" || old.focus != q.focus || old.futures != q.futures {
                        await a.update(Prices.content(q))
                        if !Task.isCancelled { audio.cue(from: old, to: q) }
                    }
                }
                do { try await Task.sleep(for: .seconds(seconds)) } catch { return }
            }
        }
    }
    @MainActor func toggle() async {
        if let a = island {
            audio.stop()
            RefreshDelegate.cancel()
            await a.end(nil,dismissalPolicy:.immediate)
            active = false
            return
        }
        guard ActivityAuthorizationInfo().areActivitiesEnabled else {
            warning = "请在 iPhone 设置中允许行情岛使用实时活动。"; return
        }
        let q = await Prices.load(focus,futures)
        quote = q
        guard q.mainPrice != "—" else { warning = "无法获取当前价格，请检查网络再试。"; return }
        do {
            _ = try Activity<QuoteIsland>.request(attributes: QuoteIsland(session: UUID()), content: Prices.content(q), pushType: nil)
            RefreshDelegate.schedule()
            active = true
            warning = ""
        } catch { warning = "启动失败，请确认安装时保留了扩展。\n" + error.localizedDescription }
    }
}
