import DayweftCore
import Foundation

let args = CommandLine.arguments.dropFirst()
if args.contains("--help") {
    print("Usage: dayweft-replay [--switching] [--forget EVENT_ID]...\nOnly affects this synthetic replay.")
    exit(0)
}
do {
    var demo = try DemoSession(args.first == "--switching" ? .switching : .resume)
    var options = args.dropFirst(demo.scenario == .switching ? 1 : 0).makeIterator()
    while let flag = options.next() {
        guard flag == "--forget", let id = options.next(),
              demo.timeline.contains(where: { $0.id == id }) else {
            print("Expected --forget followed by a visible event ID. See --help.")
            exit(2)
        }
        demo.forget(id)
    }
    print("Dayweft · Synthetic replay · \(demo.day)\n")
    print("Where did I leave off yesterday?")
    if let name = demo.projectName {
        print(name)
        for row in demo.facts {
            print("  \(row.time)  \(row.text) [\(row.id)]")
        }
        print("  Test results are unknown.")
    } else {
        print("No project evidence remains.")
    }
    print("\nTimeline · \(demo.hiddenCount) hidden")
    for row in demo.timeline {
        let prefix = row.project.map { "\($0) · " } ?? ""
        print("  [\(row.id)] \(row.time)  \(prefix)\(row.text)")
    }
} catch {
    print("Could not load the bundled demo.")
    exit(1)
}
