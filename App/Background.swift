import UIKit
import BackgroundTasks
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
    static let identifier = "com.starry8888.PriceIsland.refresh"
    static var scheduled = false

    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions options: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        BGTaskScheduler.shared.register(forTaskWithIdentifier: Self.identifier, using: .main) { task in
            let work = Task { @MainActor in
                Self.scheduled = false
                Self.schedule()
                let success = await Prices.refresh("系统后台")
                task.setTaskCompleted(success: success && !Task.isCancelled)
            }
            task.expirationHandler = { work.cancel() }
        }
        return true
    }

    static func cancel() {
        BGTaskScheduler.shared.cancel(taskRequestWithIdentifier: identifier)
        scheduled = false
    }

    static func schedule() {
        guard Prices.current != nil else { cancel(); return }
        guard !scheduled else { return }
        let request = BGAppRefreshTaskRequest(identifier: identifier)
        // The system chooses when, or whether, to run the request.
        do {
            try BGTaskScheduler.shared.submit(request)
            scheduled = true
            UserDefaults.standard.removeObject(forKey: "scheduleError")
        } catch {
            UserDefaults.standard.set(error.localizedDescription, forKey: "scheduleError")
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
