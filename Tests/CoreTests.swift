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
    func testStoreKeepsDefaultsForMissingKeys() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: dir) }
        Store(folder: dir).update { $0.targets = ["kitty"]; $0.appearance = .dark }
        XCTAssertEqual(Store(folder: dir).state.targets, ["kitty"]); XCTAssertEqual(Store(folder: dir).state.appearance, .dark)
        let file = dir.appendingPathComponent("state.json")
        try Data(#"{"accent":true}"#.utf8).write(to: file); XCTAssertTrue(Store(folder: dir).state.accent); XCTAssertEqual(Store(folder: dir).state.targets, [])
        try Data("oops".utf8).write(to: file); XCTAssertEqual(Store(folder: dir).state, AppState())
    }
}
