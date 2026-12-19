import ActivityKit
import AVFoundation
import SwiftUI

@MainActor
final class Listening: NSObject, ObservableObject {
    static let shared = Listening()
    @Published private(set) var enabled = false
    @Published private(set) var message = ""
    @Published private(set) var attempts = 0
    @Published private(set) var successes = 0
    @Published private(set) var requested: Date?
    @Published private(set) var delivered: Date?
    @Published var volume = 0.18 {
        didSet { sound?.volume = Float(volume) }
    }
    @Published var cues = true
    private var sound: AVAudioPlayer?
    private var up: AVAudioPlayer?
    private var down: AVAudioPlayer?
    private var loop: Task<Void,Never>?
    private var watcher: Task<Void,Never>?
    private var background = false
    private let session = AVAudioSession.sharedInstance()

    override init() {
        super.init()
        for event in [AVAudioSession.interruptionNotification, AVAudioSession.routeChangeNotification,
                      AVAudioSession.mediaServicesWereResetNotification] {
            NotificationCenter.default.addObserver(self, selector: #selector(audioEvent(_:)), name: event, object: nil)
        }
    }

    @objc nonisolated private func audioEvent(_ note: Notification) {
        let interrupted = note.name == AVAudioSession.interruptionNotification &&
            (note.userInfo?[AVAudioSessionInterruptionTypeKey] as? UInt) == AVAudioSession.InterruptionType.began.rawValue
        let detached = note.name == AVAudioSession.routeChangeNotification &&
            (note.userInfo?[AVAudioSessionRouteChangeReasonKey] as? UInt) == AVAudioSession.RouteChangeReason.oldDeviceUnavailable.rawValue
        guard interrupted || detached || note.name == AVAudioSession.mediaServicesWereResetNotification else { return }
        Task { @MainActor in
            if self.enabled { self.stop("音频中断或设备断开，请重新开启听盘。") }
        }
    }

    private func player(_ name: String) throws -> AVAudioPlayer {
        guard let url = Bundle.main.url(forResource: name, withExtension: "wav") else { throw CocoaError(.fileNoSuchFile) }
        let p = try AVAudioPlayer(contentsOf: url)
        p.volume = Float(volume)
        p.prepareToPlay()
        return p
    }

    func start() {
        guard !enabled, let activity = Prices.current else { return }
        do {
            try session.setCategory(.playback, mode: .default, options: [.mixWithOthers])
            try session.setActive(true)
            sound = try player("Rain")
            up = try player("Rise")
            down = try player("Fall")
            sound?.numberOfLoops = -1
            guard sound?.play() == true else { stop("无法播放环境音，请重试。"); return }
            attempts = 0; successes = 0; requested = nil; delivered = nil
            enabled = true
            message = ""
            watcher = Task {
                for await state in activity.activityStateUpdates {
                    if Task.isCancelled { return }
                    if state == .dismissed || state == .ended {
                        stop("实时活动已结束。")
                        return
                    }
                }
            }
        } catch { stop("听盘未启动：" + error.localizedDescription) }
    }

    func stop(_ reason: String = "") {
        enabled = false
        message = reason
        watcher?.cancel(); watcher = nil
        foreground()
        sound?.stop(); up?.stop(); down?.stop()
        sound = nil; up = nil; down = nil
        try? session.setActive(false, options: .notifyOthersOnDeactivation)
    }

    func foreground() {
        background = false
        loop?.cancel()
        loop = nil
        if enabled && sound?.isPlaying != true { stop("播放已暂停，请重新开启听盘。") }
    }

    func cue(from old: Quote, to next: Quote) {
        guard enabled, cues, old.focus == next.focus, old.futures == next.futures,
              let a = Double(old.mainPrice), let b = Double(next.mainPrice), a != b else { return }
        let tone = b > a ? up : down
        tone?.volume = Float(volume)
        tone?.currentTime = 0
        tone?.play()
    }

    func enterBackground(seconds: Int, focus: String, futures: Bool) {
        guard enabled, loop == nil else { return }
        background = true
        loop = Task {
            while enabled && background && !Task.isCancelled {
                guard sound?.isPlaying == true else { stop("播放已暂停，请重新开启听盘。"); return }
                guard let activity = Prices.current else { stop("实时活动已结束。"); return }
                let next = ContinuousClock.now.advanced(by: .seconds(seconds))
                attempts += 1
                requested = Date()
                let price = await Prices.load(focus, futures)
                guard !Task.isCancelled, background, enabled, Prices.current?.id == activity.id else { return }
                let old = activity.content.state
                if price.mainPrice != "—" && price.time >= old.time {
                    await activity.update(Prices.content(price))
                    guard !Task.isCancelled else { return }
                    successes += 1
                    delivered = Date()
                    message = ""
                    cue(from: old, to: price)
                } else if price.mainPrice == "—" {
                    message = "最近一次后台请求未取得报价，将按间隔重试。"
                }
                do { try await Task.sleep(until: next, clock: .continuous) }
                catch { return }
            }
        }
    }
}
struct ListeningControls: View {
    @ObservedObject var audio: Listening
    let active: Bool
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Toggle("后台听盘 · 雨声", isOn: Binding(
                get: { audio.enabled },
                set: { if $0 { audio.start() } else { audio.stop() } }
            )).disabled(!active && !audio.enabled)
            if audio.enabled {
                HStack {
                    Image(systemName: "speaker.wave.1")
                    Slider(value: $audio.volume, in: 0.03...0.65)
                    Image(systemName: "speaker.wave.3")
                }
                Toggle("涨跌提示音", isOn: $audio.cues)
            }
            Text(active ? "听盘会播放雨声，静音模式下也可能听到。播放期间尝试按所选间隔更新，耗电和流量会增加。" : "先显示到灵动岛，再开启听盘。")
                .foregroundStyle(.secondary)
            if let time = audio.requested {
                Text("后台请求 \(audio.attempts) 次 · 已提交 \(audio.successes) 次")
                Text("最近请求 " + time.formatted(.dateTime.hour().minute().second()))
                if let done = audio.delivered {
                    Text("最近提交 " + done.formatted(.dateTime.hour().minute().second()))
                }
            }
            if !audio.message.isEmpty { Text(audio.message).foregroundStyle(.orange) }
        }.font(.subheadline).tint(.mint)
    }
}
