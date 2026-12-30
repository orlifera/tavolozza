import XCTest

final class CoreTests: XCTestCase {
    private func theme(_ c: [(UInt32, Int)]) -> Theme { Theme(name: "t", swatches: Extractor.swatches(of: c.flatMap { Array(repeating: Ink($0.0), count: $0.1) })) }
    private let samples: [[(UInt32, Int)]] = [
        [(0x1b2748, 600), (0xf2ecdc, 300), (0x9cc3dd, 100)], [(0xb0432e, 500), (0x5f8fd0, 400), (0xf0ecd5, 100)],
        [(0x000000, 100)], [(0xffffff, 100)], [(0x808080, 100)], [(0xffff00, 100)], [(0x0000ff, 100)], [(0x00ff00, 50), (0xff00ff, 50)]]

    func testColoursSurviveTheRoundTrip() {
        for v: UInt32 in [0x000000, 0xffffff, 0x1b2748, 0xb0432e, 0x7fb08f, 0x00ff00] {
            let l = Lab(Ink(v)), back = LCH(l.l, l.chroma, l.hue).ink
            for (a, b) in zip(back.channels, Ink(v).channels) { XCTAssertEqual(a, b, accuracy: 0.012, Ink(v).hex) }
        }
        XCTAssertEqual(Ink(0).contrast(Ink(0xffffff)), 21, accuracy: 0.01)
    }
    func testSwatchesAreStableAndKeepSmallSpots() {
        let p = Array(repeating: Ink(0x1b2748), count: 980) + Array(repeating: Ink(0xd96b5c), count: 20)
        let s = Extractor.swatches(of: p); XCTAssertEqual(s, Extractor.swatches(of: p)); XCTAssertEqual(s.count, 2)
        XCTAssertEqual(s.map(\.weight).reduce(0, +), 1, accuracy: 0.0001); XCTAssertEqual(s[0].weight, 0.98, accuracy: 0.0001)
        XCTAssertTrue(Extractor.swatches(of: []).isEmpty)
    }
    func testEveryThemeCanBeRead() {
        for (i, c) in samples.enumerated() {
            let t = theme(c)
            for (n, s) in [("dark", t.dark), ("light", t.light)] {
                let w = "sample \(i) \(n)"
                XCTAssertEqual(s.ansi.count, 16, w)
                XCTAssertGreaterThanOrEqual(s.text.contrast(s.background), 7, w); XCTAssertGreaterThanOrEqual(s.subtext.contrast(s.background), 4.5, w)
                XCTAssertGreaterThanOrEqual(s.muted.contrast(s.background), 3, w); XCTAssertGreaterThanOrEqual(s.accent.contrast(s.background), 4.5, w); XCTAssertGreaterThanOrEqual(s.onAccent.contrast(s.accent), 4.5, w)
                for k in Array(1...6) + Array(9...14) { XCTAssertGreaterThanOrEqual(s.ansi[k].contrast(s.background), 4.5, "\(w) \(k)") }
            }
        }
    }
    func testTerminalColoursKeepTheirMeaning() {
        for c in samples { for (i, want) in Theme.hues.enumerated() { XCTAssertLessThan(abs(Theme.turn(want, Lab(theme(c).dark.ansi[i + 1]).hue)), 24) } }
        XCTAssertEqual(Theme.turn(350, 10), 20); XCTAssertEqual(Theme.turn(10, 350), -20)
    }
    func testPaletteFile() throws {
        let t = theme(samples[0]), d = try JSONEncoder().encode(t)
        XCTAssertEqual(try JSONDecoder().decode(Theme.self, from: d), t)
        XCTAssertTrue(String(decoding: d, as: UTF8.self).contains("\"background\":\"#")); XCTAssertThrowsError(try JSONDecoder().decode([Ink].self, from: Data("[\"red\"]".utf8)))
    }
    func testTargetsWriteOnlyTheirOwnFiles() throws {
        let home = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: home) }
        let s = theme(samples[0]).dark
        XCTAssertEqual(Set(Target.all.map(\.path)).count, Target.all.count)
        for t in Target.all {
            XCTAssertTrue(t.path.contains("tavolozza"), t.id)
            XCTAssertTrue(try t.write(s, home: home)); XCTAssertFalse(try t.write(s, home: home))
            let u = home.appendingPathComponent(t.path); try t.remove(home: home); XCTAssertFalse(FileManager.default.fileExists(atPath: u.path))
            try "mine".write(to: u, atomically: true, encoding: .utf8)
            XCTAssertThrowsError(try t.write(s, home: home)); try t.remove(home: home); XCTAssertEqual(try String(contentsOf: u, encoding: .utf8), "mine")
        }
    }
    func testEditorSettingsAreValid() throws {
        let j = try JSONSerialization.jsonObject(with: Data("{\(Target.editor(theme(samples[1]).light))}".utf8)) as? [String: [String: String]]
        XCTAssertEqual(j?["workbench.colorCustomizations"]?.filter { $0.key.hasPrefix("terminal.ansi") }.count, 16)
    }
    func testAccentIsTheNearestOne() {
        XCTAssertEqual([0x808080, 0xe0383e, 0x007aff, 0x62ba46, 0xf7821b].map { SystemAccent.nearest(Ink($0)) }, [-1, 0, 4, 3, 1])
    }
    func testPlainColours() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        XCTAssertEqual(Plain.parse("#1b2748"), Ink(0x1b2748)); XCTAssertEqual(Plain.parse("1B2748"), Ink(0x1b2748)); for bad in ["", "#12345", "#gggggg", "1b27481", "+12345"] { XCTAssertNil(Plain.parse(bad), bad) }
        for c in Plain.offered.map({ Ink($0) }) {
            let u = try Plain.file(c, in: d), s = try Extractor.swatches(of: u); XCTAssertEqual(try Plain.file(c, in: d), u); XCTAssertEqual(Plain.colour(of: u, in: d), c); XCTAssertEqual(Plain.name(of: u, in: d), c.hex)
            XCTAssertEqual(s.count, 1, c.hex); XCTAssertLessThan(s[0].color.distance(Lab(c)), 0.0001, c.hex)
            let t = Theme(name: c.hex, swatches: s); for k in [t.dark, t.light] { XCTAssertGreaterThanOrEqual(k.text.contrast(k.background), 7); XCTAssertGreaterThanOrEqual(k.accent.contrast(k.background), 4.5) }
        }
        XCTAssertNil(Plain.colour(of: URL(fileURLWithPath: "/x/1b2748.png"), in: d)); XCTAssertEqual(Plain.name(of: URL(fileURLWithPath: "/x/1b2748.png"), in: d), "1b2748")
    }
    func testShelf() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true); for n in ["b10.jpg", "b2.PNG", "notes.txt", ".hidden.png"] { try Data().write(to: d.appendingPathComponent(n)) }
        let other = d.appendingPathComponent("notes.txt").path
        XCTAssertEqual(Shelf.pictures(folder: d.path, added: [d.path + "/b2.PNG", "/gone.png", other]).map(\.lastPathComponent), ["b2.PNG", "b10.jpg", "notes.txt"]); XCTAssertEqual(Shelf.pictures(folder: nil, added: []), [])
    }
    private func entry(_ file: String, packed: Bool = false) throws -> [String: Any] {
        let c: [String: Any] = ["type": "imageFile", "url": ["relative": URL(fileURLWithPath: file).absoluteString]]
        return ["Content": ["Choices": [["Configuration": packed ? try PropertyListSerialization.data(fromPropertyList: c, format: .binary, options: 0) as Any : c]]], "LastUse": Date(timeIntervalSince1970: 1)]
    }
    func testSpreadReachesEverySpaceAndNothingElse() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }; try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let lock = try entry("/w/lock.jpg"), new = "/w/my new.png"
        let s: [String: Any] = ["AllSpacesAndDisplays": ["Idle": lock], "Displays": ["d": ["Desktop": try entry(new, packed: true), "Idle": lock]],
                                "Spaces": ["1": ["Default": ["Desktop": try entry("/w/old.jpg"), "Idle": lock], "Displays": ["d": ["Desktop": try entry("/w/old.jpg", packed: true)]]], "": ["Default": ["Idle": lock]]]]
        let file = d.appendingPathComponent("Index.plist"), backup = d.appendingPathComponent("before.plist"); let raw = try PropertyListSerialization.data(fromPropertyList: s, format: .binary, options: 0); try raw.write(to: file)
        XCTAssertThrowsError(try WallpaperStore.spread("/w/missing.png", store: file, backup: backup, wait: 0)); XCTAssertEqual(try Data(contentsOf: file), raw, "nothing changes if the picture was never recorded")
        XCTAssertEqual(try WallpaperStore.spread(new, store: file, backup: backup), 2); XCTAssertEqual(try Data(contentsOf: backup), raw)
        var after = WallpaperStore.read(file)!, all: [String?] = []; WallpaperStore.walk(&after) { all.append(WallpaperStore.path($0)); return nil }; XCTAssertEqual(all, [new, new, new])
        XCTAssertEqual(WallpaperStore.path((after["AllSpacesAndDisplays"] as! [String: [String: Any]])["Idle"]!), "/w/lock.jpg")
        XCTAssertEqual(try WallpaperStore.spread(new, store: file, backup: backup), 0)
    }
    func testStoreKeepsDefaultsForMissingKeys() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: dir) }
        Store(folder: dir).update { $0.targets = ["kitty"]; $0.appearance = .dark }
        XCTAssertEqual(Store(folder: dir).state.targets, ["kitty"]); XCTAssertEqual(Store(folder: dir).state.appearance, .dark)
        let file = dir.appendingPathComponent("state.json")
        try Data(#"{"accent":true}"#.utf8).write(to: file); XCTAssertTrue(Store(folder: dir).state.accent); XCTAssertEqual(Store(folder: dir).state.targets, [])
        try Data("oops".utf8).write(to: file); XCTAssertEqual(Store(folder: dir).state, AppState())
    }
    func testADamagedFileIsKept() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let file = d.appendingPathComponent("state.json"); try Data("oops".utf8).write(to: file)
        let s = Store(folder: d); XCTAssertEqual(s.state, AppState())
        var told = 0; s.onChange.append { told += 1 }
        s.update { $0.accent = true }; s.update { $0.accent = true }; XCTAssertEqual(told, 1, "the same value again is not a change")
        XCTAssertEqual(try String(contentsOf: file.appendingPathExtension("damaged"), encoding: .utf8), "oops"); XCTAssertTrue(Store(folder: d).state.accent)
        XCTAssertEqual(try FileManager.default.attributesOfItem(atPath: file.path)[.posixPermissions] as? Int, 0o600)
    }
    func testAnEmptySettingsFileKeepsEveryDefault() throws { XCTAssertEqual(try JSONDecoder().decode(AppState.self, from: Data("{}".utf8)), AppState()) }
    func testAPictureWithoutPixelsStillGivesAReadableTheme() {
        let t = Theme(name: "t", swatches: []); for s in [t.dark, t.light] { XCTAssertGreaterThanOrEqual(s.text.contrast(s.background), 7); XCTAssertGreaterThanOrEqual(s.accent.contrast(s.background), 4.5) }
    }
    func testErrorsNameTheFile() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }; try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let bad = d.appendingPathComponent("broken.png"); try Data("no".utf8).write(to: bad)
        XCTAssertThrowsError(try Extractor.swatches(of: bad)) { XCTAssertEqual($0.localizedDescription, "Could not read broken.png as a picture") }
        let t = Target.all[0], u = d.appendingPathComponent(t.path); try FileManager.default.createDirectory(at: u.deletingLastPathComponent(), withIntermediateDirectories: true); try Data("mine".utf8).write(to: u)
        XCTAssertThrowsError(try t.write(theme(samples[0]).dark, home: d)) { XCTAssertTrue($0.localizedDescription.hasPrefix("~/" + t.path)) }
    }
    func testSpreadReplacesPlainColoursAndKeepsWhatItDoesNotKnow() throws {
        var s: [String: Any] = ["Displays": ["d": ["Desktop": try entry("/w/new.png")], "odd": 7], "Spaces": ["1": ["Default": ["Desktop": ["Content": ["Shuffle": "none"]]]], "2": ["Default": ["Desktop": ["Content": ["Choices": [["Configuration": ["type": "color"]]]]]]], "odd": "x"]]
        XCTAssertEqual(WallpaperStore.spread("/w/new.png", in: &s), 2)
        var all: [String?] = []; WallpaperStore.walk(&s) { all.append(WallpaperStore.path($0)); return nil }; XCTAssertEqual(all, ["/w/new.png", "/w/new.png", "/w/new.png"])
        XCTAssertEqual((s["Displays"] as? [String: Any])?["odd"] as? Int, 7); XCTAssertEqual((s["Spaces"] as? [String: Any])?["odd"] as? String, "x")
    }
    func testSpreadWaitsForTheSystem() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }; try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let file = d.appendingPathComponent("Index.plist"), raw = try PropertyListSerialization.data(fromPropertyList: ["Displays": ["a": ["Desktop": try entry("/w/new.png")], "b": ["Desktop": try entry("/w/old.png")]]], format: .binary, options: 0)
        DispatchQueue.global().asyncAfter(deadline: .now() + 0.3) { try? raw.write(to: file, options: .atomic) }
        XCTAssertEqual(try WallpaperStore.spread("/w/new.png", store: file, backup: d.appendingPathComponent("before.plist"), wait: 20), 1)
    }
}
