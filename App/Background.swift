import UIKit
import ActivityKit
import AppIntents

struct IslandShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(intent: ReloadPrice(), phrases: ["刷新\(.applicationName)报价"],
                    shortTitle: "刷新行情岛", systemImageName: "arrow.clockwise")
    }
}

@MainActor
final class RefreshDelegate: NSObject, UIApplicationDelegate {
    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions options: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        UserDefaults.standard.removeObject(forKey: "scheduleError")
        if Prices.current != nil { Self.schedule() }
        return true
    }

    static func cancel() {
        UIApplication.shared.setMinimumBackgroundFetchInterval(UIApplication.backgroundFetchIntervalNever)
    }

    static func schedule() {
        guard Prices.current != nil else { cancel(); return }
        UIApplication.shared.setMinimumBackgroundFetchInterval(UIApplication.backgroundFetchIntervalMinimum)
    }

    func application(_ application: UIApplication,
                     performFetchWithCompletionHandler completionHandler: @escaping (UIBackgroundFetchResult) -> Void) {
        if Listening.shared.enabled { completionHandler(.noData); return }
        let defaults = UserDefaults.standard
        defaults.set(Date().timeIntervalSince1970, forKey: "systemWake")
        guard Prices.current != nil else {
            defaults.set("无活动", forKey: "fetchResult")
            Self.cancel()
            completionHandler(.noData)
            return
        }
        defaults.set("请求中", forKey: "fetchResult")
        Task { @MainActor in
            let updated = await Prices.refresh("系统后台")
            defaults.set(updated ? "已更新" : "未获取新报价", forKey: "fetchResult")
            completionHandler(updated ? .newData : .failed)
        }
    }
}

// Protect only the single in-flight request when leaving the app.
@MainActor
final class ExitRefresh {
    static let shared = ExitRefresh()
    private var token: UIBackgroundTaskIdentifier = .invalid
    private var work: Task<Void, Never>?
    func start() {
        guard Prices.current != nil, work == nil else { return }
        RefreshDelegate.schedule()
        token = UIApplication.shared.beginBackgroundTask(withName: "Update visible quote") {
            self.cancel()
        }
        work = Task {
            _ = await Prices.refresh("离开应用")
            if !Task.isCancelled { finish() }
        }
    }
    func cancel() {
        work?.cancel()
        finish()
    }
    private func finish() {
        work = nil
        let saved = token
        token = .invalid
        if saved != .invalid { UIApplication.shared.endBackgroundTask(saved) }
    }
}
