import Foundation

enum Appearance: String, Codable, CaseIterable { case system, dark, light }

/// What the app remembers. A key that is missing from the file keeps its default.
struct AppState: Codable, Equatable {
    /// nil follows the wallpaper.
    var picture: String?
    var appearance = Appearance.system
    /// Ids of the programs that get a file. None, until someone asks for it.
    var targets: [String] = []
    var accent = false
    /// The accent setting from before Tavolozza changed it. `hadAccent` tells "none" from "not saved".
    var hadAccent = false
    var oldAccent: Int?

    init() {}
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        picture = try c.decodeIfPresent(String.self, forKey: .picture)
        appearance = try c.decodeIfPresent(Appearance.self, forKey: .appearance) ?? .system
        targets = try c.decodeIfPresent([String].self, forKey: .targets) ?? []
        accent = try c.decodeIfPresent(Bool.self, forKey: .accent) ?? false
        hadAccent = try c.decodeIfPresent(Bool.self, forKey: .hadAccent) ?? false
        oldAccent = try c.decodeIfPresent(Int.self, forKey: .oldAccent)
    }
}

/// The eight accents that macOS offers, by the number it stores.
enum SystemAccent {
    static let hues: [(value: Int, hue: Double)] = [(0, 25), (1, 55), (2, 90), (3, 140), (4, 255), (5, 315), (6, 355)]
    static func nearest(_ c: Ink) -> Int {
        let l = Lab(c); if l.chroma < 0.03 { return -1 } // graphite
        return hues.min { abs(Theme.turn($0.hue, l.hue)) < abs(Theme.turn($1.hue, l.hue)) }!.value
    }
}
