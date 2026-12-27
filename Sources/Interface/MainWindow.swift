import ServiceManagement
import SwiftUI
import UniformTypeIdentifiers

extension Ink { var color: Color { let c = channels; return Color(.sRGB, red: c[0], green: c[1], blue: c[2]) } }

@MainActor enum MainWindow {
    private static var window: NSWindow?
    static func make() -> NSWindow {
        let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 860, height: 600), styleMask: [.titled, .closable, .miniaturizable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "Tavolozza"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true; w.isReleasedWhenClosed = false
        let v = NSHostingView(rootView: MainView()); v.safeAreaRegions = []; w.contentView = v; w.setContentSize(CGSize(width: 860, height: 600)); w.center(); return w
    }
    static func show() { if window == nil { window = make() }; NSApp.activate(); window?.makeKeyAndOrderFront(nil) }
}

struct MainView: View {
    private var engine: Engine { .shared }
    var body: some View {
        if let t = engine.theme, let s = engine.scheme {
            HStack(spacing: 0) {
                Showcase(theme: t, scheme: s).frame(width: 500)
                Controls(scheme: s).frame(width: 360)
            }
            .frame(width: 860, height: 600).background(s.background.color).foregroundStyle(s.text.color).tint(s.accent.color)
            .environment(\.colorScheme, engine.isDark ? .dark : .light).ignoresSafeArea()
        } else {
            ContentUnavailableView { Label("No picture yet", systemImage: "paintpalette") } description: { Text(engine.problem ?? "Reading the wallpaper…") } actions: { Button("Choose a picture…", action: choosePicture) }
                .frame(width: 860, height: 600)
        }
    }
}
@MainActor func choosePicture() {
    let p = NSOpenPanel(); p.allowedContentTypes = [.image]
    if p.runModal() == .OK, let u = p.url { store.update { $0.picture = u.path } }
}

/// The picture, its colours, and how text looks in them.
private struct Showcase: View {
    let theme: Theme, scheme: Scheme
    var body: some View {
        VStack(spacing: 0) {
            Color.clear.frame(height: 270)
                .overlay { if let p = Engine.shared.picture { Image(nsImage: p).resizable().scaledToFill() } }.clipped()
                .accessibilityLabel("The picture \(theme.name)")
            HStack(spacing: 0) {
                ForEach(Array([("Background", scheme.background), ("Surface", scheme.surface), ("Border", scheme.border), ("Muted", scheme.muted), ("Text", scheme.text), ("Accent", scheme.accent)].enumerated()), id: \.offset) { _, c in Chip(name: c.0, ink: c.1) }
                ForEach(1..<7) { i in Chip(name: ["Red", "Green", "Yellow", "Blue", "Magenta", "Cyan"][i - 1], ink: scheme.ansi[i]) }
            }.frame(height: 64)
            Sample(s: scheme).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading).padding(24)
        }
    }
}
private struct Chip: View {
    let name: String, ink: Ink
    @State private var copied = false
    var body: some View {
        Button { copy(ink.hex); copied = true; Task { try? await Task.sleep(for: .seconds(1)); copied = false } } label: {
            Rectangle().fill(ink.color).overlay { if copied { Image(systemName: "checkmark").foregroundStyle(ink.luminance > 0.3 ? .black : .white) } }
        }.buttonStyle(.plain).help("\(name) \(ink.hex): click to copy").accessibilityLabel("Copy \(name), \(ink.hex)")
    }
}
private struct Sample: View {
    let s: Scheme
    private func t(_ v: String, _ i: Ink) -> Text { Text(v).foregroundStyle(i.color) }
    var body: some View {
        let a = s.ansi
        VStack(alignment: .leading, spacing: 7) {
            Text("\(t("~/projects/tavolozza", a[4])) \(t("main", a[5]))")
            Text("\(t("❯", s.accent)) git status --short")
            Text("\(t(" M", a[3])) Sources/Core/Theme.swift")
            Text("\(t("??", a[1])) docs/images/")
            Text("\(t("❯", s.accent)) swift test")
            Text("\(t("✔", a[2])) Every colour can be read \(t("(0.18 s)", s.muted))")
            Text("\(t("// ", s.muted))\(t("contrast with the background: \(String(format: "%.1f", s.text.contrast(s.background)))", s.muted))")
        }.font(.system(size: 13.5, design: .monospaced))
    }
}

private struct Controls: View {
    let scheme: Scheme
    @State private var login = SMAppService.mainApp.status == .enabled
    private func bind(_ k: WritableKeyPath<AppState, Bool>) -> Binding<Bool> { Binding(get: { store.state[keyPath: k] }, set: { v in store.update { $0[keyPath: k] = v } }) }
    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            VStack(alignment: .leading, spacing: 4) {
                Text(Engine.shared.theme?.name ?? "").font(.system(size: 24, weight: .semibold)).lineLimit(1)
                Text(store.state.picture == nil ? "From your wallpaper" : "From a picture you chose").foregroundStyle(scheme.subtext.color)
            }
            HStack {
                Button("Choose a picture…", action: choosePicture)
                if store.state.picture != nil { Button("Follow the wallpaper") { store.update { $0.picture = nil } } }
            }
            if let p = Engine.shared.problem { Text(p).font(.callout).foregroundStyle(scheme.ansi[1].color).fixedSize(horizontal: false, vertical: true) }
            Picker("Appearance", selection: Binding(get: { store.state.appearance }, set: { v in store.update { $0.appearance = v } })) {
                Text("System").tag(Appearance.system); Text("Dark").tag(Appearance.dark); Text("Light").tag(Appearance.light)
            }.pickerStyle(.segmented)
            VStack(alignment: .leading, spacing: 9) {
                Text("Colour these programs").font(.headline)
                ForEach(Target.all) { TargetRow(target: $0, scheme: scheme) }
                HStack { Text("VS Code and Cursor"); Spacer(); CopyButton(title: "Copy settings", text: Target.editor(scheme)) }
            }
            Spacer(minLength: 0)
            VStack(alignment: .leading, spacing: 8) {
                Toggle("Match the macOS accent colour", isOn: bind(\.accent)).help("Uses the nearest of the accents that macOS offers. Switching it off brings yours back.")
                Toggle("Open at login", isOn: Binding(get: { login }, set: { on in
                    guard customData == nil else { return }
                    try? on ? SMAppService.mainApp.register() : SMAppService.mainApp.unregister(); login = SMAppService.mainApp.status == .enabled
                }))
            }.toggleStyle(.checkbox)
        }
        .padding(EdgeInsets(top: 40, leading: 26, bottom: 24, trailing: 26)).frame(maxHeight: .infinity, alignment: .top).background(scheme.surface.color)
    }
}
private struct TargetRow: View {
    let target: Target, scheme: Scheme
    private var on: Bool { store.state.targets.contains(target.id) }
    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            HStack {
                Text(target.name); Spacer()
                if on, target.id != "warp" { CopyButton(title: "Copy setup line", text: target.hint) }
                Toggle(target.name, isOn: Binding(get: { on }, set: { v in store.update { $0.targets.removeAll { $0 == target.id }; if v { $0.targets.append(target.id) } } })).toggleStyle(Switch(scheme: scheme)).labelsHidden()
            }
            if on { Text(Engine.shared.targetProblems[target.id] ?? target.hint).font(.system(size: 11, design: .monospaced)).foregroundStyle((Engine.shared.targetProblems[target.id] == nil ? scheme.subtext : scheme.ansi[1]).color).lineLimit(2).textSelection(.enabled) }
        }
    }
}
/// A switch in the theme's own colours, which also shows its state while the window is in the background.
private struct Switch: ToggleStyle {
    let scheme: Scheme
    func makeBody(configuration c: Configuration) -> some View {
        Button { c.isOn.toggle() } label: {
            Capsule().fill((c.isOn ? scheme.accent : scheme.border).color).frame(width: 36, height: 20)
                .overlay(alignment: c.isOn ? .trailing : .leading) { Circle().fill((c.isOn ? scheme.onAccent : scheme.text).color).padding(3) }
                .animation(.easeOut(duration: 0.15), value: c.isOn).contentShape(Capsule())
        }
        .buttonStyle(.plain).accessibilityRepresentation { Toggle(isOn: c.$isOn) { c.label } }
    }
}
private struct CopyButton: View {
    let title, text: String
    @State private var done = false
    var body: some View { Button(done ? "Copied" : title) { copy(text); done = true; Task { try? await Task.sleep(for: .seconds(1.5)); done = false } }.controlSize(.small) }
}
