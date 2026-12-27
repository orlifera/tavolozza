import Foundation

/// A program that can wear the theme. Tavolozza writes one file of its own for it and never edits the program's settings.
struct Target: Identifiable {
    let id, name: String
    /// In the home folder.
    let path: String
    /// What to add to the program's own settings, once.
    let hint: String
    let render: (Scheme) -> String

    static let mark = "# Written by Tavolozza. Changes here are replaced."
    static let all: [Target] = [
        Target(id: "ghostty", name: "Ghostty", path: ".config/ghostty/themes/tavolozza", hint: "theme = tavolozza") { s in
            text(s.ansi.enumerated().map { "palette = \($0.offset)=\($0.element.hex)" } + ["background = \(s.background.hex)", "foreground = \(s.text.hex)", "cursor-color = \(s.accent.hex)", "cursor-text = \(s.onAccent.hex)", "selection-background = \(s.border.hex)", "selection-foreground = \(s.text.hex)"])
        },
        Target(id: "kitty", name: "kitty", path: ".config/kitty/tavolozza.conf", hint: "include tavolozza.conf") { s in
            text(["background \(s.background.hex)", "foreground \(s.text.hex)", "cursor \(s.accent.hex)", "cursor_text_color \(s.onAccent.hex)", "selection_background \(s.border.hex)", "selection_foreground \(s.text.hex)", "url_color \(s.accent.hex)"] + s.ansi.enumerated().map { "color\($0.offset) \($0.element.hex)" })
        },
        Target(id: "alacritty", name: "Alacritty", path: ".config/alacritty/tavolozza.toml", hint: "general.import = [\"~/.config/alacritty/tavolozza.toml\"]") { s in
            func block(_ n: String, _ from: Int) -> [String] { ["", "[colors.\(n)]"] + names.indices.map { "\(names[$0]) = \"\(s.ansi[from + $0].hex)\"" } }
            return text(["[colors.primary]", "background = \"\(s.background.hex)\"", "foreground = \"\(s.text.hex)\"", "", "[colors.cursor]", "text = \"\(s.onAccent.hex)\"", "cursor = \"\(s.accent.hex)\"", "", "[colors.selection]", "text = \"\(s.text.hex)\"", "background = \"\(s.border.hex)\""] + block("normal", 0) + block("bright", 8))
        },
        Target(id: "warp", name: "Warp", path: ".warp/themes/tavolozza.yaml", hint: "Settings > Appearance > Themes > Tavolozza") { s in
            func block(_ from: Int) -> [String] { names.indices.map { "    \(names[$0]): '\(s.ansi[from + $0].hex)'" } }
            return text(["name: Tavolozza", "accent: '\(s.accent.hex)'", "cursor: '\(s.accent.hex)'", "background: '\(s.background.hex)'", "foreground: '\(s.text.hex)'", "details: \(s.background.luminance < 0.18 ? "darker" : "lighter")", "terminal_colors:", "  normal:"] + block(0) + ["  bright:"] + block(8))
        },
        Target(id: "btop", name: "btop", path: ".config/btop/themes/tavolozza.theme", hint: "color_theme = \"tavolozza\"") { s in
            let red = s.ansi[1], green = s.ansi[2], yellow = s.ansi[3], blue = s.ansi[4], magenta = s.ansi[5], cyan = s.ansi[6]
            var l = [("main_bg", s.background), ("main_fg", s.text), ("title", s.text), ("hi_fg", s.accent), ("selected_bg", s.border), ("selected_fg", s.text), ("inactive_fg", s.muted), ("graph_text", s.subtext), ("meter_bg", s.border), ("proc_misc", s.accent)]
            l += ["cpu_box", "mem_box", "net_box", "proc_box", "div_line"].map { ($0, s.border) }
            for (k, c) in [("temp", [cyan, yellow, red]), ("cpu", [s.accent, yellow, red]), ("free", [green, green, green]), ("cached", [blue, blue, blue]), ("available", [cyan, cyan, cyan]), ("used", [s.accent, yellow, red]), ("download", [blue, cyan, s.text]), ("upload", [magenta, magenta, s.text]), ("process", [s.accent, yellow, red])] { l += zip(["start", "mid", "end"], c).map { ("\(k)_\($0)", $1) } }
            return text(l.map { "theme[\($0)]=\"\($1.hex)\"" })
        },
        Target(id: "fzf", name: "fzf", path: ".config/tavolozza/fzf.sh", hint: "source ~/.config/tavolozza/fzf.sh") { s in
            let c = [("fg", s.text), ("hl", s.accent), ("fg+", s.text), ("bg+", s.surface), ("hl+", s.accent), ("info", s.subtext), ("prompt", s.accent), ("pointer", s.accent), ("marker", s.ansi[2]), ("spinner", s.accent), ("header", s.subtext), ("border", s.border)].map { "\($0):\($1.hex)" }.joined(separator: ",")
            return text(["export FZF_DEFAULT_OPTS=\"${FZF_DEFAULT_OPTS:-} --color=\(c)\""])
        }]
    private static let names = ["black", "red", "green", "yellow", "blue", "magenta", "cyan", "white"]
    private static func text(_ l: [String]) -> String { ([mark] + l).joined(separator: "\n") + "\n" }

    enum Problem: LocalizedError { case taken(String); var errorDescription: String? { if case .taken(let p) = self { "~/\(p) already exists and is not Tavolozza's, so it was left alone" } else { nil } } }
    /// Returns whether the file changed. A file that someone else wrote is never replaced.
    @discardableResult func write(_ s: Scheme, home: URL) throws -> Bool {
        let url = home.appendingPathComponent(path), new = render(s)
        if FileManager.default.fileExists(atPath: url.path) {
            guard let old = try? String(contentsOf: url, encoding: .utf8), old.hasPrefix(Self.mark) else { throw Problem.taken(path) }
            if old == new { return false }
        }
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try new.write(to: url, atomically: true, encoding: .utf8); return true
    }
    func remove(home: URL) throws {
        let url = home.appendingPathComponent(path)
        guard let old = try? String(contentsOf: url, encoding: .utf8), old.hasPrefix(Self.mark) else { return }
        try FileManager.default.removeItem(at: url)
    }

    /// For VS Code, Cursor and their relatives: the part to paste into settings.json.
    static func editor(_ s: Scheme) -> String {
        let a = s.ansi.map(\.hex)
        let colours = names.map(\.capitalized), ansiNames = colours + colours.map { "Bright" + $0 }
        var ui: [(String, String)] = [("editor.background", s.background.hex), ("editor.foreground", s.text.hex), ("editorCursor.foreground", s.accent.hex), ("editor.selectionBackground", s.border.hex), ("editor.lineHighlightBackground", s.surface.hex), ("editorLineNumber.foreground", s.muted.hex), ("editorLineNumber.activeForeground", s.text.hex),
            ("sideBar.background", s.surface.hex), ("sideBar.foreground", s.subtext.hex), ("activityBar.background", s.surface.hex), ("activityBar.foreground", s.accent.hex), ("titleBar.activeBackground", s.surface.hex), ("titleBar.activeForeground", s.text.hex), ("statusBar.background", s.surface.hex), ("statusBar.foreground", s.subtext.hex),
            ("tab.activeBackground", s.background.hex), ("tab.inactiveBackground", s.surface.hex), ("tab.activeBorderTop", s.accent.hex), ("button.background", s.accent.hex), ("button.foreground", s.onAccent.hex), ("focusBorder", s.accent.hex), ("panel.border", s.border.hex), ("terminal.background", s.background.hex), ("terminal.foreground", s.text.hex)]
        for (n, c) in zip(ansiNames, a) { ui.append(("terminal.ansi" + n, c)) }
        let code: [(String, String)] = [("comments", s.muted.hex), ("strings", a[2]), ("keywords", a[5]), ("numbers", a[3]), ("types", a[6]), ("functions", a[4]), ("variables", s.text.hex)]
        func block(_ l: [(String, String)]) -> String { l.map { "    \"\($0)\": \"\($1)\"" }.joined(separator: ",\n") }
        return "\"workbench.colorCustomizations\": {\n\(block(ui))\n},\n\"editor.tokenColorCustomizations\": {\n\(block(code))\n}\n"
    }
}
