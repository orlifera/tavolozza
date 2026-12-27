import AppKit

@MainActor final class AppDelegate: NSObject, NSApplicationDelegate {
    private var item: NSStatusItem?

    func applicationDidFinishLaunching(_ n: Notification) {
        #if DEBUG
        if let p = ProcessInfo.processInfo.environment["TAVOLOZZA_SNAPSHOT"], customData != nil { Engine.shared.start(); Gallery.shared.refresh(); Snapshot.take(to: p); return }
        if let p = ProcessInfo.processInfo.environment["TAVOLOZZA_USE"], customData != nil { // tries the button from a script
            Engine.shared.start(); for x in p.split(separator: ",").map(String.init) { if let c = Plain.parse(x) { Engine.shared.use(c) } else { Engine.shared.use(URL(fileURLWithPath: x)) } }
            DispatchQueue.main.asyncAfter(deadline: .now() + 9) { print("theme \(Engine.shared.theme?.name ?? "-"), working \(Engine.shared.working), problem \(Engine.shared.problem ?? "none")"); exit(0) }; return
        }
        #endif
        if customData == nil, let id = Bundle.main.bundleIdentifier, NSRunningApplication.runningApplications(withBundleIdentifier: id).contains(where: { $0 != .current }) { NSApp.terminate(nil); return }
        NSApp.mainMenu = Self.mainMenu()
        let first = !FileManager.default.fileExists(atPath: dataFolder.path)
        Engine.shared.start(); Gallery.shared.refresh()
        store.onChange.append { Gallery.shared.refresh() }
        let i = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength), m = NSMenu()
        i.button?.image = NSImage(systemSymbolName: "paintpalette", accessibilityDescription: "Tavolozza")
        for (t, a, k) in [("Open Tavolozza", #selector(open), ""), ("Read the Picture Again", #selector(refresh), ""), ("Quit Tavolozza", #selector(quit), "q")] { m.addItem(withTitle: t, action: a, keyEquivalent: k).target = self }
        i.menu = m; item = i
        if first { MainWindow.show() }
    }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool { MainWindow.show(); return false }
    @objc private func open() { MainWindow.show() }
    @objc private func refresh() { Engine.shared.check(force: true) }
    @objc private func quit() { NSApp.terminate(nil) }

    /// Never on screen, but it is what makes ⌘C and ⌘W work in the window.
    private static func mainMenu() -> NSMenu {
        let main = NSMenu()
        for (title, items) in [("Tavolozza", [("Quit Tavolozza", #selector(NSApplication.terminate), "q")]), ("Edit", [("Copy", #selector(NSText.copy(_:)), "c"), ("Paste", #selector(NSText.paste(_:)), "v"), ("Select All", #selector(NSText.selectAll), "a")]), ("Window", [("Close", #selector(NSWindow.performClose), "w")])] {
            let m = NSMenu(title: title); for (t, a, k) in items { m.addItem(withTitle: t, action: a, keyEquivalent: k) }
            let i = NSMenuItem(title: title, action: nil, keyEquivalent: ""); i.submenu = m; main.addItem(i)
        }
        return main
    }
}
