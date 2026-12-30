import Foundation

/// The system's wallpaper store. The public call only reaches the Space in view, so the others are changed here.
/// It keeps one entry per Space and display, buried in nested binary property lists. The lock screen part is not touched.
enum WallpaperStore {
    static let file = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/com.apple.wallpaper/Store/Index.plist")
    typealias Node = [String: Any]

    static func read(_ url: URL) -> Node? { (try? Data(contentsOf: url)).flatMap { try? PropertyListSerialization.propertyList(from: $0, format: nil) } as? Node }
    private static func desktop(_ n: Node) -> Node? { ((n["Default"] as? Node ?? n)["Desktop"] as? Node).flatMap { $0["Content"] == nil ? nil : $0 } }
    /// The image file that a Desktop entry shows.
    static func path(_ desktop: Node) -> String? {
        for c in (desktop["Content"] as? Node)?["Choices"] as? [Node] ?? [] {
            let raw = c["Configuration"], conf = raw as? Node ?? (raw as? Data).flatMap { try? PropertyListSerialization.propertyList(from: $0, format: nil) } as? Node
            if let s = (conf?["url"] as? Node)?["relative"] as? String, let u = URL(string: s) { return u.path }
        }
        return nil
    }
    /// Visits the Desktop entry of every Space and display. A returned value replaces it.
    static func walk(_ s: inout Node, _ visit: (Node) -> Node?) {
        func one(_ n: Node) -> Node {
            guard let d = desktop(n), let new = visit(d) else { return n }
            var n = n
            if var inner = n["Default"] as? Node { inner["Desktop"] = new; n["Default"] = inner } else { n["Desktop"] = new }
            return n
        }
        func each(_ v: Any?) -> Node? { (v as? Node)?.mapValues { ($0 as? Node).map(one) ?? $0 } }
        if let spaces = s["Spaces"] as? Node {
            s["Spaces"] = spaces.mapValues { v -> Any in
                guard var n = v as? Node else { return v }
                n = one(n); if let d = each(n["Displays"]) { n["Displays"] = d }
                return n
            }
        }
        if let d = each(s["Displays"]) { s["Displays"] = d }
    }
    /// Gives every Space and display the entry that shows `picture`. Returns how many changed, or nil if no entry shows it yet.
    static func spread(_ picture: String, in s: inout Node) -> Int? {
        var content: Any?, n = 0
        walk(&s) { if content == nil, path($0) == picture { content = $0["Content"] }; return nil }
        guard let content else { return nil }
        walk(&s) { d in guard path(d) != picture else { return nil }; n += 1; var d = d; d["Content"] = content; return d }
        return n
    }
    /// Waits until the system has recorded `picture`, which was just set, then spreads it. The store from before is kept in `backup`.
    static func spread(_ picture: String, store: URL = file, backup: URL, wait: TimeInterval = 6) throws -> Int {
        let end = Date.now.addingTimeInterval(wait)
        var s = read(store) ?? [:], changed = spread(picture, in: &s)
        while changed == nil {
            if Date.now > end { throw CocoaError(.fileReadUnknown, userInfo: [NSLocalizedDescriptionKey: "The wallpaper changed on this Space, but macOS did not let Tavolozza change the others."]) }
            Thread.sleep(forTimeInterval: 0.15); s = read(store) ?? [:]; changed = spread(picture, in: &s)
        }
        guard let n = changed, n > 0 else { return 0 }
        try Data(contentsOf: store).write(to: backup, options: .atomic)
        try PropertyListSerialization.data(fromPropertyList: s, format: .binary, options: 0).write(to: store, options: .atomic); return n
    }
}
