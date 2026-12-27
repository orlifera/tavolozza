import AppKit

/// Set TAVOLOZZA_DATA to run against another folder, for example while developing. Such a copy writes the programs' files
/// inside that folder too, and leaves the accent colour and running programs alone.
let customData = ProcessInfo.processInfo.environment["TAVOLOZZA_DATA"]
let dataFolder = customData.map { URL(fileURLWithPath: $0, isDirectory: true) }
    ?? FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("Tavolozza", isDirectory: true)
let homeFolder = customData == nil ? FileManager.default.homeDirectoryForCurrentUser : dataFolder.appendingPathComponent("home", isDirectory: true)
/// A development copy may change the real desktop only with TAVOLOZZA_DESKTOP=1.
let changesDesktop = ProcessInfo.processInfo.environment["TAVOLOZZA_DESKTOP"] != nil
let store = Store(folder: dataFolder)

@MainActor func every(_ seconds: TimeInterval, _ work: @escaping @MainActor () -> Void) {
    let t = Timer(timeInterval: seconds, repeats: true) { _ in MainActor.assumeIsolated(work) }
    t.tolerance = seconds / 5; RunLoop.main.add(t, forMode: .common)
}
func copy(_ s: String) { NSPasteboard.general.clearContents(); NSPasteboard.general.setString(s, forType: .string) }
