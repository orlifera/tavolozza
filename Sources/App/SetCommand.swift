import AppKit

/// `Tavolozza set <picture or #colour>`: changes the wallpaper. A running Tavolozza then follows with the colours.
@MainActor enum SetCommand {
    static func run(_ what: String) -> Int32 {
        do {
            let u = try Plain.parse(what).map { try Plain.file($0, in: dataFolder) } ?? URL(fileURLWithPath: (what as NSString).expandingTildeInPath).standardizedFileURL
            _ = try Extractor.swatches(of: u) // only what can be read as a picture
            try Desktop.show(u); let n = store.state.everySpace ? try Desktop.spread(u) : 0
            DistributedNotificationCenter.default().postNotificationName(Desktop.changed, object: nil, userInfo: nil, deliverImmediately: true)
            print("wallpaper -> \(Plain.name(of: u, in: dataFolder))" + (n > 0 ? ", also on \(n) more" : "")); return 0
        } catch { FileHandle.standardError.write(Data((error.localizedDescription + "\n").utf8)); return 1 }
    }
}
