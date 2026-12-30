#if DEBUG
import AppKit

/// Draws the window into a file without showing it, for the pictures in the README. Not part of release builds.
@MainActor enum Snapshot {
    static func take(to path: String) {
        let w = MainWindow.make()
        w.appearance = NSAppearance(named: Engine.shared.isDark ? .darkAqua : .aqua)
        Shot.save(w, to: path) { Gallery.shared.pictures.allSatisfy { Gallery.shared.looks[$0] != nil || Gallery.shared.unreadable.contains($0) } }
    }
}
#endif
