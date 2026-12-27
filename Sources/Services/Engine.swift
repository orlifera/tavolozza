import AppKit
import Observation

/// Follows the wallpaper, makes the theme and hands it to the programs that were switched on.
@MainActor @Observable final class Engine {
    static let shared = Engine()
    nonisolated static let changed = Notification.Name("app.tavolozza.palette")
    private(set) var theme: Theme?
    private(set) var picture: NSImage?
    private(set) var problem: String?
    /// The file the colours come from.
    private(set) var source: URL?
    /// True while the other Spaces are being changed.
    private(set) var working = false
    @ObservationIgnored private var next: URL?
    /// By target id.
    private(set) var targetProblems: [String: String] = [:]
    @ObservationIgnored private var seen: (path: String, date: Date?)?
    @ObservationIgnored private var watch: NSKeyValueObservation?

    var isDark: Bool {
        switch store.state.appearance { case .dark: true; case .light: false; case .system: NSApp.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua }
    }
    var scheme: Scheme? { theme.map { isDark ? $0.dark : $0.light } }

    func start() {
        check()
        store.onChange.append { [weak self] in self?.check(); self?.apply() }
        every(15) { [weak self] in self?.check() }
        for n in [NSWorkspace.activeSpaceDidChangeNotification, NSWorkspace.didWakeNotification] {
            NSWorkspace.shared.notificationCenter.addObserver(forName: n, object: nil, queue: .main) { _ in MainActor.assumeIsolated { Engine.shared.check() } }
        }
        DistributedNotificationCenter.default().addObserver(forName: Desktop.changed, object: nil, queue: .main) { _ in
            MainActor.assumeIsolated { if customData == nil { store.update { $0.picture = nil }; Engine.shared.check() } }
        }
        watch = NSApp.observe(\.effectiveAppearance) { _, _ in Task { @MainActor in Engine.shared.apply() } }
    }
    /// Makes this the wallpaper. The colours follow.
    func use(_ u: URL) {
        guard customData == nil || changesDesktop else { store.update { $0.picture = u.path }; return } // a development copy leaves the desktop alone
        problem = nil; next = u; guard !working else { return }; working = true
        Task {
            while let u = next {
                next = nil
                do {
                    try Desktop.show(u); store.update { $0.picture = nil }; check()
                    if store.state.everySpace { try await Task.detached { _ = try Desktop.spread(u) }.value }
                } catch { problem = error.localizedDescription }
            }
            working = false; check()
        }
    }
    func use(_ c: Ink) { do { use(try Plain.file(c, in: dataFolder)) } catch { problem = error.localizedDescription } }

    /// Reads the picture again if it is another one than last time.
    func check(force: Bool = false) {
        guard let u = store.state.picture.map({ URL(fileURLWithPath: $0) }) ?? NSScreen.main.flatMap({ NSWorkspace.shared.desktopImageURL(for: $0) }) else { return }
        let date = (try? FileManager.default.attributesOfItem(atPath: u.path))?[.modificationDate] as? Date
        if !force, let seen, seen.path == u.path, seen.date == date { return }
        seen = (u.path, date); source = u.standardizedFileURL
        do {
            theme = Theme(name: Plain.name(of: u, in: dataFolder), swatches: try Extractor.swatches(of: u))
            picture = NSImage(contentsOf: u); problem = nil; publish(); apply()
        } catch { problem = "This wallpaper is not a still picture, so its colours cannot be read. Choose a picture or a plain colour below." }
    }
    /// The file that other apps read, and a message to those that are running.
    private func publish() {
        guard let theme else { return }
        do {
            let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
            try FileManager.default.createDirectory(at: dataFolder, withIntermediateDirectories: true)
            try e.encode(theme).write(to: dataFolder.appendingPathComponent("palette.json"), options: .atomic)
            if customData == nil { DistributedNotificationCenter.default().postNotificationName(Self.changed, object: nil, userInfo: nil, deliverImmediately: true) }
        } catch { problem = error.localizedDescription }
    }
    private func apply() {
        guard let scheme else { return }
        for t in Target.all {
            do {
                if store.state.targets.contains(t.id) {
                    if try t.write(scheme, home: homeFolder), t.id == "ghostty", customData == nil { Self.reloadGhostty() }
                } else { try t.remove(home: homeFolder) }
                targetProblems[t.id] = nil
            } catch { targetProblems[t.id] = error.localizedDescription }
        }
        if customData == nil { Accent.apply(scheme.accent) }
    }
    /// Ghostty reads its settings again on this signal.
    private static func reloadGhostty() {
        for a in NSWorkspace.shared.runningApplications where a.bundleIdentifier == "com.mitchellh.ghostty" { kill(a.processIdentifier, SIGUSR2) }
    }
}

/// The accent colour of macOS. There is no public call to set it, so this writes the same setting as System Settings.
@MainActor enum Accent {
    private static let key = "AppleAccentColor" as CFString
    private static var current: Int? { CFPreferencesCopyValue(key, kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesAnyHost) as? Int }
    static func apply(_ c: Ink) {
        if store.state.accent {
            if !store.state.hadAccent { let old = current; store.update { $0.hadAccent = true; $0.oldAccent = old } }
            set(SystemAccent.nearest(c))
        } else if store.state.hadAccent { let old = store.state.oldAccent; store.update { $0.hadAccent = false; $0.oldAccent = nil }; set(old) }
    }
    private static func set(_ v: Int?) {
        guard v != current else { return }
        CFPreferencesSetValue(key, v.map { $0 as CFNumber }, kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
        CFPreferencesSynchronize(kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
        for n in ["AppleColorPreferencesChangedNotification", "AppleAquaColorVariantChanged"] { DistributedNotificationCenter.default().postNotificationName(.init(n), object: nil, userInfo: nil, deliverImmediately: true) }
    }
}
