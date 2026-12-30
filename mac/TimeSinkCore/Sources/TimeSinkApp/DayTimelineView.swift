import SwiftUI
import TimeSinkCore

/// One device's day as a slim 24-hour bar (Timeline layout): on in one colour, the running hour in another, asleep hatched.
/// Answers to the pointer by hour, like the hourly chart.
struct DayTimelineView: View {
    let on: [ClosedRange<Double>]
    let asleep: [ClosedRange<Double>]
    /// Time on from here is drawn in `nowColor`: the start of the running hour, 1 for none.
    let nowFrom: Double
    let color: Color
    let nowColor: Color
    let height: CGFloat
    @Binding var selectedHour: Int?
    let tip: (Int) -> String

    @State private var hovered: Int?

    var body: some View {
        GeometryReader { geo in
            let width = geo.size.width
            let (track, nap) = (ThemeColors.borderSubtle, ThemeColors.textMuted)
            Canvas { ctx, size in
                func span(_ r: ClosedRange<Double>) -> CGRect {
                    let x = r.lowerBound * size.width
                    return CGRect(x: x, y: 0, width: max(1, r.upperBound * size.width - x), height: size.height)
                }
                ctx.clip(to: Path(roundedRect: CGRect(origin: .zero, size: size), cornerRadius: size.height / 2))
                ctx.fill(Path(CGRect(origin: .zero, size: size)), with: .color(track))
                for sleep in asleep {
                    var hatch = ctx
                    hatch.clip(to: Path(span(sleep)))
                    var lines = Path()
                    var x = span(sleep).minX - size.height
                    while x < span(sleep).maxX {
                        lines.move(to: CGPoint(x: x, y: size.height))
                        lines.addLine(to: CGPoint(x: x + size.height, y: 0))
                        x += 3
                    }
                    hatch.stroke(lines, with: .color(nap), lineWidth: 1.2)
                }
                for r in on {
                    if min(r.upperBound, nowFrom) > r.lowerBound { ctx.fill(Path(span(r.lowerBound...min(r.upperBound, nowFrom))), with: .color(color)) }
                    if r.upperBound > max(r.lowerBound, nowFrom) { ctx.fill(Path(span(max(r.lowerBound, nowFrom)...r.upperBound)), with: .color(nowColor)) }
                }
            }
            .overlay(alignment: .topLeading) {
                if let hovered, hovered != selectedHour { outline(hovered, width).opacity(0.45) }
                if let selectedHour { outline(selectedHour, width) }
            }
            .padding(.vertical, 4) // the bar is a few points tall: the pointer may miss it by this much
            .contentShape(Rectangle())
            .onContinuousHover { phase in
                if case .active(let p) = phase { hovered = min(23, max(0, Int(p.x / max(1, width) * 24))) } else { hovered = nil }
            }
            .onTapGesture(coordinateSpace: .local) { p in
                let hour = min(23, max(0, Int(p.x / max(1, width) * 24)))
                withAnimation(.easeInOut(duration: 0.18)) { selectedHour = selectedHour == hour ? nil : hour }
            }
            .clickableCursor()
            .help(hovered.map(tip) ?? "")
            .padding(.vertical, -4)
        }
        .frame(height: height)
        .accessibilityHidden(true)
    }

    private func outline(_ hour: Int, _ width: CGFloat) -> some View {
        RoundedRectangle(cornerRadius: 2)
            .strokeBorder(ThemeColors.accent, lineWidth: 1.5)
            .frame(width: width / 24, height: height + 4)
            .offset(x: CGFloat(hour) / 24 * width, y: -2)
    }
}

/// The hours under a day's chart: each label centred on its hour, the ends flush, and one that would touch another left out.
struct DayAxisView: View {
    /// Where the current time is written among the hours; nil for not at all.
    var now: (fraction: Double, label: String)?

    var body: some View {
        let (accent, muted) = (ThemeColors.accent, ThemeColors.textMuted)
        Canvas { ctx, size in
            var taken: [ClosedRange<CGFloat>] = []
            func draw(_ at: Double, _ label: String, now: Bool) {
                let text = ctx.resolve(Text(label).font(.system(size: 10, weight: now ? .bold : .regular)).foregroundStyle(now ? accent : muted))
                let w = text.measure(in: size).width
                let x = min(max(0, at * size.width - w / 2), max(0, size.width - w))
                if taken.contains(where: { x < $0.upperBound + 4 && x + w > $0.lowerBound - 4 }) { return }
                taken.append(x...(x + w))
                ctx.draw(text, at: CGPoint(x: x, y: size.height / 2), anchor: .leading)
            }
            if let now { draw(now.fraction, now.label, now: true) }
            for (hour, label) in [(0, "12 am"), (24, "12 am"), (12, "12 pm"), (6, "6 am"), (18, "6 pm")] { draw(Double(hour) / 24, label, now: false) }
        }
        .frame(height: 14)
        .accessibilityHidden(true)
    }
}

/// The dot of the running pill: it blinks and sends out a ring. Still when the popover is closed or Reduce Motion is on.
struct RunningDot: View {
    let moving: Bool
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        let on = moving && !reduceMotion
        TimelineView(.animation(minimumInterval: 1.0 / 20, paused: !on)) { context in
            let t = on ? context.date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: 1.6) / 1.6 : 0
            let spread = min(1, t / 0.7)
            Circle()
                .fill(ThemeColors.accent)
                .opacity(on ? Self.dim(t) : 1)
                .frame(width: 7, height: 7)
                .background(Circle().fill(ThemeColors.accent).frame(width: 13, height: 13).scaleEffect(on ? 0.55 + 0.95 * spread : 1).opacity(on ? 0.7 * (1 - spread) : 0.25))
        }
    }

    static func dim(_ t: Double) -> Double {
        switch t {
        case ..<0.45: return 1
        case ..<0.7: return 1 - 0.7 * (t - 0.45) / 0.25
        case ..<0.85: return 0.3
        default: return 0.3 + 0.7 * (t - 0.85) / 0.15
        }
    }
}
