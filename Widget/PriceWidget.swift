import WidgetKit
import SwiftUI
import ActivityKit
import AppIntents

struct Panel: View {
    let q: Quote
    let stale: Bool
    var body: some View {
        VStack(spacing: 8) {
            HStack {
                Text("BINANCE").bold().foregroundStyle(.yellow)
                Text(q.market + " · USDT")
                Spacer()
                if stale { Text("已过期").foregroundStyle(.orange) }
                Text(q.time, style: .time)
            }.font(.caption)
            HStack {
                ForEach(["BTC","ETH"], id: \.self) { coin in
                    VStack(alignment: .leading) {
                        Text(coin).font(.caption.bold()).foregroundStyle(coin == q.focus ? Color.mint : Color.secondary)
                        Text(stale ? "—" : (coin == "BTC" ? q.btc : q.eth))
                            .font(.title3.bold()).monospacedDigit().lineLimit(1).minimumScaleFactor(0.65)
                    }.frame(maxWidth: .infinity, alignment: .leading)
                }
                Button(intent: ReloadPrice()) {
                    Label("刷新", systemImage: "arrow.clockwise")
                        .font(.caption.bold())
                }.buttonStyle(.bordered).tint(.mint)
            }
        }.padding(.horizontal, 8)
    }
}

@main
struct PriceWidget: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: QuoteIsland.self) { context in
            Panel(q: context.state, stale: context.isStale)
                .padding(12).activityBackgroundTint(.black).foregroundStyle(.white)
        } dynamicIsland: { context in
            let q = context.state
            return DynamicIsland {
                DynamicIslandExpandedRegion(.center) {
                    Panel(q: q, stale: context.isStale)
                }
            } compactLeading: {
                Text(q.focus).font(.system(size: 12, weight: .bold, design: .rounded))
                    .foregroundStyle(q.futures ? Color.orange : Color.mint)
            } compactTrailing: {
                Text(context.isStale ? "待刷新" : q.mainPrice)
                    .font(.system(size: 13, weight: .semibold, design: .rounded))
                    .monospacedDigit().lineLimit(1).minimumScaleFactor(0.68)
            } minimal: {
                Text(q.focus).font(.caption2.bold())
            }
        }
    }
}
