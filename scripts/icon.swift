// Draws the app icon: swift scripts/icon.swift   (writes Resources/icon.icns and site/icon.png)
import AppKit

func draw(_ px: Int) -> Data {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let t = NSAffineTransform(); t.scale(by: CGFloat(px) / 1024); t.concat()
    func c(_ v: Int) -> NSColor { NSColor(srgbRed: CGFloat(v >> 16) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1) }
    NSBezierPath(roundedRect: NSRect(x: 100, y: 100, width: 824, height: 824), xRadius: 186, yRadius: 186).addClip()
    NSGradient(colors: [c(0x1a283a), c(0x0f1c2d)])!.draw(in: NSRect(x: 100, y: 100, width: 824, height: 824), angle: -90)
    // A painter's palette, seen from above, with the colours that the Great Wave gives.
    let p = NSBezierPath()
    p.move(to: NSPoint(x: 512, y: 812))
    p.curve(to: NSPoint(x: 196, y: 512), controlPoint1: NSPoint(x: 330, y: 812), controlPoint2: NSPoint(x: 196, y: 680))
    p.curve(to: NSPoint(x: 520, y: 212), controlPoint1: NSPoint(x: 196, y: 340), controlPoint2: NSPoint(x: 340, y: 212))
    p.curve(to: NSPoint(x: 600, y: 366), controlPoint1: NSPoint(x: 640, y: 212), controlPoint2: NSPoint(x: 560, y: 306))
    p.curve(to: NSPoint(x: 828, y: 520), controlPoint1: NSPoint(x: 660, y: 452), controlPoint2: NSPoint(x: 828, y: 340))
    p.curve(to: NSPoint(x: 512, y: 812), controlPoint1: NSPoint(x: 828, y: 690), controlPoint2: NSPoint(x: 690, y: 812)); p.close()
    NSGradient(colors: [c(0xf6ecd8), c(0xe0ceb4)])!.draw(in: p, angle: -90)
    for (x, y, s, v) in [(300, 500, 112, 0xda9c96), (366, 632, 118, 0xcaac7f), (512, 690, 118, 0x91bb91), (656, 624, 112, 0x71bdc1), (330, 352, 112, 0x4a6791)] as [(CGFloat, CGFloat, CGFloat, Int)] {
        c(v).setFill(); NSBezierPath(ovalIn: NSRect(x: x - s / 2, y: y - s / 2, width: s, height: s)).fill()
    }
    NSGraphicsContext.restoreGraphicsState(); return r.representation(using: .png, properties: [:])!
}
let set = FileManager.default.temporaryDirectory.appendingPathComponent("tavolozza.iconset"); try? FileManager.default.removeItem(at: set); try! FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
for s in [16, 32, 128, 256, 512] { try! draw(s).write(to: set.appendingPathComponent("icon_\(s)x\(s).png")); try! draw(s * 2).write(to: set.appendingPathComponent("icon_\(s)x\(s)@2x.png")) }
let p = Process(); p.executableURL = URL(fileURLWithPath: "/usr/bin/iconutil"); p.arguments = ["-c", "icns", set.path, "-o", "Resources/icon.icns"]; try! p.run(); p.waitUntilExit()
try! draw(256).write(to: URL(fileURLWithPath: "site/icon.png"))
