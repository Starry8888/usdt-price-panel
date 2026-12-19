import Foundation
import ActivityKit
import AppIntents

struct QuoteIsland: ActivityAttributes {
    struct ContentState: Codable, Hashable {
        var btc: String
        var eth: String
        var time: Date
        var focus: String
        var futures: Bool
        var mainPrice: String { focus == "BTC" ? btc : eth }
        var market: String { futures ? "永续" : "现货" }
    }
    let session: UUID
}

typealias Quote = QuoteIsland.ContentState

enum Prices {
    struct Item: Decodable { let symbol: String; let price: String }

    static func read(_ coin: String, futures: Bool) async -> String {
        let base = futures ? "https://fapi.binance.com/fapi/v2" : "https://api.binance.com/api/v3"
        guard let url = URL(string: base + "/ticker/price?symbol=" + coin + "USDT") else { return "—" }
        do {
            let request = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 8)
            let (data, response) = try await URLSession.shared.data(for: request)
            guard (response as? HTTPURLResponse)?.statusCode == 200 else { return "—" }
            let row = try JSONDecoder().decode(Item.self, from: data)
            guard row.symbol == coin + "USDT", let n = Double(row.price), n.isFinite, n > 0 else { return "—" }
            return String(format: "%.2f", locale: Locale(identifier: "en_US_POSIX"), n)
        } catch { return "—" }
    }

    static func load(_ focus: String, _ futures: Bool) async -> Quote {
        async let b = read("BTC", futures: futures)
        async let e = read("ETH", futures: futures)
        let pair = await (b, e)
        return Quote(btc: pair.0, eth: pair.1, time: Date(), focus: focus, futures: futures)
    }
    static func content(_ q: Quote) -> ActivityContent<Quote> {
        ActivityContent(state: q, staleDate: q.time.addingTimeInterval(45))
    }
}

struct ReloadPrice: LiveActivityIntent {
    static var title: LocalizedStringResource = "刷新行情岛"
    static var openAppWhenRun: Bool = false
    func perform() async throws -> some IntentResult {
        for a in Activity<QuoteIsland>.activities {
            let old = a.content.state
            let q = await Prices.load(old.focus, old.futures)
            let current = a.content.state
            if current.focus == old.focus && current.futures == old.futures && current.time <= q.time {
                await a.update(Prices.content(q))
            }
        }
        return .result()
    }
}
