import SwiftUI
import ActivityKit

@main
struct PriceIslandApp: App {
    var body: some Scene { WindowGroup { Home() } }
}

struct Home: View {
    @Environment(\.scenePhase) var phase
    @AppStorage("coin") var focus = "BTC"
    @AppStorage("futures") var futures = false
    @AppStorage("seconds") var seconds = 10
    @State var quote: Quote?
    @State var warning = ""
    @State var active = false
    @State var working = false
    @State var cycle = UUID()

    var island: Activity<QuoteIsland>? {
        Activity<QuoteIsland>.activities.first { $0.activityState == .active || $0.activityState == .stale }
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
                        Text("前台刷新")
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
                    if !warning.isEmpty { Text(warning).foregroundStyle(.orange) }
                    Text("轻点币种切换收起时的报价。绿色币种为现货，橙色为永续。长按灵动岛查看两币或点刷新。后台可能暂停，报价超过 45 秒后标记为待刷新。")
                        .font(.footnote).foregroundStyle(.secondary)
                }.padding(20)
            }.background(Color(white:0.075)).navigationTitle("行情岛")
        }
        .preferredColorScheme(.dark)
        .disabled(working)
        .task(id: "\(focus)-\(futures)-\(seconds)-\(phase == .active)-\(cycle)") {
            guard phase == .active else { return }
            quote = nil
            while !Task.isCancelled {
                let q = await Prices.load(focus,futures)
                guard !Task.isCancelled else { return }
                quote = q
                active = island != nil
                warning = q.mainPrice == "—" ? "报价暂不可用，请检查币安接口连接。" : ""
                if let a = island { await a.update(Prices.content(q)) }
                do { try await Task.sleep(for: .seconds(seconds)) } catch { return }
            }
        }
    }
    @MainActor func toggle() async {
        if let a = island {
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
            active = true
            warning = ""
        } catch { warning = "启动失败，请确认安装时保留了扩展。\n" + error.localizedDescription }
    }
}
