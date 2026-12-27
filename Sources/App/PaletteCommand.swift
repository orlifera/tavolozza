import Foundation

/// `Tavolozza palette <picture>`: prints the theme of a picture and changes nothing.
enum PaletteCommand {
    static func run(_ path: String) -> Int32 {
        do {
            let u = URL(fileURLWithPath: path), t = Theme(name: u.deletingPathExtension().lastPathComponent, swatches: try Extractor.swatches(of: u))
            let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys]
            print(String(decoding: try e.encode(t), as: UTF8.self)); return 0
        } catch { FileHandle.standardError.write(Data((error.localizedDescription + "\n").utf8)); return 1 }
    }
}
