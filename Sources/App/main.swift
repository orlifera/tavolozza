import AppKit

let arguments = Array(CommandLine.arguments.dropFirst())
if arguments.first == "palette", arguments.count > 1 { exit(PaletteCommand.run(arguments[1])) }

if arguments.first == "set", arguments.count > 1 { exit(MainActor.assumeIsolated { SetCommand.run(arguments[1]) }) }

let app = NSApplication.shared
let delegate = MainActor.assumeIsolated { AppDelegate() }
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
