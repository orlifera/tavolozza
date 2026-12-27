import CoreGraphics
import Foundation
import ImageIO

/// Plain colours. macOS only takes pictures, so each colour becomes a small picture of itself.
enum Plain {
    static let offered: [UInt32] = [0x111214, 0x1b2748, 0x173b3f, 0x2f4a36, 0x4a2636, 0xb0432e, 0xd98f4e, 0xd7b580, 0x7f9c8a, 0x7fa6c4, 0xb7a6cf, 0xe9dfcc]
    /// Reads "#1b2748" or "1b2748".
    static func parse(_ s: String) -> Ink? { let h = s.hasPrefix("#") ? String(s.dropFirst()) : s; return h.count == 6 && h.allSatisfy(\.isHexDigit) ? UInt32(h, radix: 16).map { Ink($0) } : nil }
    static func folder(in data: URL) -> URL { data.appendingPathComponent("Colours", isDirectory: true) }
    static func file(_ c: Ink, in data: URL) throws -> URL {
        let u = folder(in: data).appendingPathComponent(String(c.hex.dropFirst()) + ".png"); if FileManager.default.fileExists(atPath: u.path) { return u }
        try FileManager.default.createDirectory(at: folder(in: data), withIntermediateDirectories: true)
        let v = c.channels, w = 640, h = 400
        guard let x = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { throw CocoaError(.fileWriteUnknown) }
        x.setFillColor(CGColor(srgbRed: v[0], green: v[1], blue: v[2], alpha: 1)); x.fill(CGRect(x: 0, y: 0, width: w, height: h))
        guard let i = x.makeImage(), let d = CGImageDestinationCreateWithURL(u as CFURL, "public.png" as CFString, 1, nil) else { throw CocoaError(.fileWriteUnknown) }
        CGImageDestinationAddImage(d, i, nil); guard CGImageDestinationFinalize(d) else { throw CocoaError(.fileWriteUnknown) }
        return u
    }
    /// The colour, if the file is one of ours.
    static func colour(of u: URL, in data: URL) -> Ink? { u.deletingLastPathComponent().standardizedFileURL.path == folder(in: data).standardizedFileURL.path ? parse(u.deletingPathExtension().lastPathComponent) : nil }
    static func name(of u: URL, in data: URL) -> String { colour(of: u, in: data)?.hex ?? u.deletingPathExtension().lastPathComponent }
}

/// The pictures on offer: those in the folder, then the ones added by hand.
enum Shelf {
    static let kinds: Set<String> = ["jpg", "jpeg", "png", "heic", "heif", "tif", "tiff", "webp", "avif"]
    static func pictures(folder: String?, added: [String]) -> [URL] {
        let inside = folder.flatMap { try? FileManager.default.contentsOfDirectory(at: URL(fileURLWithPath: $0), includingPropertiesForKeys: nil, options: .skipsHiddenFiles) } ?? []
        let a = inside.filter { kinds.contains($0.pathExtension.lowercased()) }.sorted { $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending }.map(\.standardizedFileURL)
        return a + added.map { URL(fileURLWithPath: $0).standardizedFileURL }.filter { u in !a.contains(u) && FileManager.default.fileExists(atPath: u.path) }
    }
}
