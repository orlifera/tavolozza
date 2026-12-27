import ServiceManagement
import SwiftUI
import UniformTypeIdentifiers

extension Ink { var color: Color { let c = channels; return Color(.sRGB, red: c[0], green: c[1], blue: c[2]) } }

@MainActor enum MainWindow {
    private static var window: NSWindow?
    static func make() -> NSWindow {
        let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 1000, height: 700), styleMask: [.titled, .closable, .miniaturizable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "Tavolozza"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true; w.isReleasedWhenClosed = false
        let v = NSHostingView(rootView: MainView()); v.safeAreaRegions = []; w.contentView = v; w.setContentSize(CGSize(width: 1000, height: 700)); w.center(); return w
    }
    static func show() { if window == nil { window = make() }; NSApp.activate(); window?.makeKeyAndOrderFront(nil); Gallery.shared.refresh() }
}

struct MainView: View {
    private var engine: Engine { .shared }
    private static let blank = Theme(name: "", swatches: [Swatch(color: Lab(Ink(0x2f4550)), weight: 1)])
    var body: some View {
        if let t = engine.theme, let s = engine.scheme {
            HStack(spacing: 0) {
                VStack(spacing: 0) { Showcase(theme: t, scheme: s).frame(height: 264); Wallpapers(scheme: s) }.frame(width: 650)
                Controls(scheme: s).frame(width: 350)
            }
            .frame(width: 1000, height: 700).background(s.background.color).foregroundStyle(s.text.color).tint(s.accent.color)
            .environment(\.colorScheme, engine.isDark ? .dark : .light).ignoresSafeArea()
        } else {
            let t = Self.blank, s = engine.isDark ? t.dark : t.light // no wallpaper can be read, so the gallery is the way in
            VStack(spacing: 0) {
                VStack(spacing: 10) {
                    Text("Choose a wallpaper").font(.system(size: 24, weight: .semibold))
                    Text(engine.problem ?? "Reading your wallpaper…").foregroundStyle(s.subtext.color).multilineTextAlignment(.center).frame(maxWidth: 520)
                    Button("Take only the colours of a picture…", action: choosePicture)
                }.frame(maxWidth: .infinity).frame(height: 200).background(s.surface.color)
                Wallpapers(scheme: s)
            }
            .frame(width: 1000, height: 700).background(s.background.color).foregroundStyle(s.text.color).tint(s.accent.color)
            .environment(\.colorScheme, engine.isDark ? .dark : .light).ignoresSafeArea()
        }
    }
}
@MainActor func choosePicture() {
    let p = NSOpenPanel(); p.allowedContentTypes = [.image]
    p.message = "Only the colours come from this picture. Your wallpaper stays as it is."
    if p.runModal() == .OK, let u = p.url { store.update { $0.picture = u.path } }
}
@MainActor func addPictures() {
    let p = NSOpenPanel(); p.allowedContentTypes = [.image]; p.allowsMultipleSelection = true; p.prompt = "Add"
    if p.runModal() == .OK { add(p.urls) }
}
@MainActor func add(_ urls: [URL]) { store.update { s in for u in urls where Shelf.kinds.contains(u.pathExtension.lowercased()) && !s.added.contains(u.path) { s.added.append(u.path) } } }
@MainActor func chooseFolder() {
    let p = NSOpenPanel(); p.canChooseDirectories = true; p.canChooseFiles = false; p.prompt = "Use this folder"
    if p.runModal() == .OK, let u = p.url { store.update { $0.folder = u.path } }
}

/// The picture, its colours, and how text looks in them.
private struct Showcase: View {
    let theme: Theme, scheme: Scheme
    var body: some View {
        VStack(spacing: 0) {
            Color.clear.overlay { if let p = Engine.shared.picture { Image(nsImage: p).resizable().scaledToFill() } }.clipped().accessibilityLabel("The picture \(theme.name)")
                .overlay(alignment: .bottomTrailing) { Sample(s: scheme).padding(16).background(scheme.background.color, in: .rect(cornerRadius: 12)).padding(16) }
            HStack(spacing: 0) {
                ForEach(Array([("Background", scheme.background), ("Surface", scheme.surface), ("Border", scheme.border), ("Muted", scheme.muted), ("Text", scheme.text), ("Accent", scheme.accent)].enumerated()), id: \.offset) { _, c in Chip(name: c.0, ink: c.1) }
                ForEach(1..<7) { i in Chip(name: ["Red", "Green", "Yellow", "Blue", "Magenta", "Cyan"][i - 1], ink: scheme.ansi[i]) }
            }.frame(height: 40)
        }
    }
}

/// The gallery and the plain colours. A click changes the wallpaper, and the colours follow.
private struct Wallpapers: View {
    let scheme: Scheme
    @State private var draft = Color(.sRGB, red: 0.42, green: 0.36, blue: 0.58)
    private var gallery: Gallery { .shared }
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                HStack(spacing: 10) {
                    Text("Plain colours").font(.headline); Spacer()
                    ColorPicker("Your own colour", selection: $draft, supportsOpacity: false)
                    Button("Use it") {
                        guard let c = NSColor(draft).usingColorSpace(.sRGB) else { return }
                        func byte(_ v: CGFloat) -> UInt32 { UInt32((min(1, max(0, v)) * 255).rounded()) }
                        let k = Ink(byte(c.redComponent) << 16 | byte(c.greenComponent) << 8 | byte(c.blueComponent))
                        store.update { s in if !Plain.offered.contains(k.rgb), !s.colours.contains(k.hex) { s.colours.append(k.hex) } }; Engine.shared.use(k)
                    }
                }
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: 12), spacing: 6) {
                    ForEach(Plain.offered, id: \.self) { spot(Ink($0), own: false) }
                    ForEach(store.state.colours, id: \.self) { if let c = Plain.parse($0) { spot(c, own: true) } }
                }
                HStack {
                    Text("Wallpapers").font(.headline).padding(.vertical, 2); if Engine.shared.working { ProgressView().controlSize(.small).accessibilityLabel("Changing the other Spaces") }
                    Spacer(); Button("Add pictures…", action: addPictures); Button("Choose folder…", action: chooseFolder).help(Gallery.folder ?? "No folder chosen")
                }
                if gallery.pictures.isEmpty { Text("Choose the folder where you keep wallpapers, or drop pictures here.").foregroundStyle(scheme.subtext.color).frame(maxWidth: .infinity, minHeight: 90) }
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 14), count: 3), spacing: 14) { ForEach(gallery.pictures, id: \.self) { Tile(file: $0, scheme: scheme) } }
            }.padding(EdgeInsets(top: 20, leading: 24, bottom: 24, trailing: 24))
        }
        .dropDestination(for: URL.self) { u, _ in add(u); return true }
    }
    private func spot(_ c: Ink, own: Bool) -> some View {
        let on = Engine.shared.source.flatMap { Plain.colour(of: $0, in: dataFolder) } == c
        return Button { Engine.shared.use(c) } label: {
            RoundedRectangle(cornerRadius: 9).fill(c.color).frame(height: 32).overlay { RoundedRectangle(cornerRadius: 9).strokeBorder(scheme.border.color) }
                .padding(3).overlay { if on { RoundedRectangle(cornerRadius: 12).strokeBorder(scheme.accent.color, lineWidth: 2.5) } }
        }
        .buttonStyle(.plain).help(c.hex).accessibilityLabel("Plain colour \(c.hex)").accessibilityAddTraits(on ? .isSelected : [])
        .contextMenu { Button("Copy \(c.hex)") { copy(c.hex) }; if own { Button("Remove") { store.update { $0.colours.removeAll { $0 == c.hex } } } } }
    }
}
private struct Tile: View {
    let file: URL, scheme: Scheme
    var body: some View {
        let look = Gallery.shared.looks[file], bad = Gallery.shared.unreadable.contains(file), on = Engine.shared.source == file, name = file.deletingPathExtension().lastPathComponent
        Button { Engine.shared.use(file) } label: {
            VStack(alignment: .leading, spacing: 6) {
                VStack(spacing: 0) {
                    scheme.surface.color.frame(height: 98)
                        .overlay { if let look { Image(nsImage: look.image).resizable().scaledToFill() } else if bad { Text("Can’t be read").foregroundStyle(scheme.subtext.color) } }.clipped()
                    if let s = look.map({ Engine.shared.isDark ? $0.theme.dark : $0.theme.light }) {
                        HStack(spacing: 0) { ForEach(Array(([s.background, s.accent] + s.ansi[1...6] + [s.text]).enumerated()), id: \.offset) { $0.element.color } }.frame(height: 14)
                    } else { scheme.border.color.frame(height: 14) }
                }
                .clipShape(.rect(cornerRadius: 10)).padding(3).overlay { if on { RoundedRectangle(cornerRadius: 13).strokeBorder(scheme.accent.color, lineWidth: 2.5) } }
                Text(name).font(.callout).lineLimit(1).truncationMode(.middle).padding(.leading, 5)
            }.contentShape(.rect)
        }
        .buttonStyle(.plain).disabled(bad).accessibilityLabel("Wallpaper \(name)").accessibilityAddTraits(on ? .isSelected : [])
        .contextMenu {
            Button("Take only the colours") { store.update { $0.picture = file.path } }
            Button("Show in Finder") { NSWorkspace.shared.activateFileViewerSelecting([file]) }
            if store.state.added.contains(file.path) { Button("Remove from this list") { store.update { $0.added.removeAll { $0 == file.path } } } }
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
        VStack(alignment: .leading, spacing: 5) {
            Text("\(t("~/projects/tavolozza", a[4])) \(t("main", a[5]))")
            Text("\(t("❯", s.accent)) git status --short")
            Text("\(t(" M", a[3])) Sources/Core/Theme.swift")
            Text("\(t("??", a[1])) docs/images/")
            Text("\(t("✔", a[2])) Every colour can be read \(t("(0.18 s)", s.muted))")
        }.font(.system(size: 12, design: .monospaced))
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
                Text(store.state.picture == nil || customData != nil ? "Wallpaper and colours" : "Only the colours. Your wallpaper is another one.").foregroundStyle(scheme.subtext.color)
            }
            if store.state.picture != nil, customData == nil { Button("Follow the wallpaper") { store.update { $0.picture = nil } } }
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
                Toggle("Change the wallpaper on every Space", isOn: bind(\.everySpace))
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
