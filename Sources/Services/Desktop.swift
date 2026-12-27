import AppKit
import ImageIO
import Observation

/// Puts a picture on the desktop.
enum Desktop {
    /// Told to a running Tavolozza after the command changed the wallpaper.
    static let changed = Notification.Name("app.tavolozza.wallpaper")
    @MainActor static func show(_ u: URL) throws {
        for s in NSScreen.screens { try NSWorkspace.shared.setDesktopImageURL(u, for: s, options: [.imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue, .allowClipping: true]) }
    }
    /// The same on the Spaces that are not in view. Takes a moment. Returns how many changed.
    @discardableResult static func spread(_ u: URL) throws -> Int {
        try FileManager.default.createDirectory(at: dataFolder, withIntermediateDirectories: true)
        let n = try WallpaperStore.spread(u.path, backup: dataFolder.appendingPathComponent("wallpapers-before.plist"))
        if n > 0 { // the agent restarts by itself and reads the store again
            let k = Process(); k.executableURL = URL(fileURLWithPath: "/usr/bin/killall"); k.arguments = ["WallpaperAgent"]; k.standardError = FileHandle.nullDevice; try? k.run(); k.waitUntilExit()
        }
        return n
    }
}

/// The gallery: small pictures and their themes, read in the background.
@MainActor @Observable final class Gallery {
    static let shared = Gallery()
    struct Look { var image: NSImage, theme: Theme }
    private(set) var pictures: [URL] = []
    private(set) var looks: [URL: Look] = [:]
    private(set) var unreadable: Set<URL> = []
    @ObservationIgnored private var dates: [URL: Date] = [:]
    @ObservationIgnored private var work: Task<Void, Never>?

    /// The folder in use. Without a choice, Pictures/Wallpapers if there is one.
    static var folder: String? {
        store.state.folder ?? { let p = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Pictures/Wallpapers").path; return FileManager.default.fileExists(atPath: p) ? p : nil }()
    }
    func refresh() {
        let new = Shelf.pictures(folder: Self.folder, added: store.state.added); if new != pictures { pictures = new }
        work?.cancel()
        work = Task {
            for u in new {
                let date = (try? FileManager.default.attributesOfItem(atPath: u.path))?[.modificationDate] as? Date ?? .distantPast
                if dates[u] == date { continue }
                let found = await Task.detached(priority: .userInitiated) { () -> (CGImage, Theme)? in
                    guard let s = try? Extractor.swatches(of: u), let src = CGImageSourceCreateWithURL(u as CFURL, nil),
                          let i = CGImageSourceCreateThumbnailAtIndex(src, 0, [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceThumbnailMaxPixelSize: 440, kCGImageSourceCreateThumbnailWithTransform: true] as CFDictionary) else { return nil }
                    return (i, Theme(name: u.deletingPathExtension().lastPathComponent, swatches: s))
                }.value
                if Task.isCancelled { return }
                dates[u] = date
                if let (i, t) = found { looks[u] = Look(image: NSImage(cgImage: i, size: .zero), theme: t); unreadable.remove(u) } else { unreadable.insert(u) }
            }
        }
    }
}
