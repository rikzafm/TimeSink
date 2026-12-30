import SwiftUI
import TimeSinkCore

/// What stands above every tab: the title, the device switch, the Games and Settings buttons and the tabs, in one of two
/// arrangements.
public struct HeaderView: View {
    @ObservedObject var state: AppState
    let style: HeaderStyle
    /// The tab marked as open; nil for the one that is.
    let tab: AppTab?

    public init(state: AppState, style: HeaderStyle, tab: AppTab? = nil) {
        self.state = state
        self.style = style
        self.tab = tab
    }

    public var body: some View {
        switch style {
        case .twoRows:
            VStack(spacing: 0) {
                HStack(spacing: 2) {
                    TitleMark(scale: 1.2)
                        .padding(.top, 4)
                    Spacer(minLength: 0)
                    tools
                }
                .padding(.leading, 16)
                .padding(.trailing, 12)
                .frame(height: 44)
                TabBarView(state: state, tab: tab, spread: true)
                    .bottomRule()
            }
        case .oneRow:
            HStack(spacing: 2) {
                TabBarView(state: state, tab: tab, spread: false)
                Spacer(minLength: 0)
                tools
            }
            .padding(.leading, 9)
            .padding(.trailing, 10)
            .frame(height: 47)
            .bottomRule()
        }
    }

    @ViewBuilder
    private var tools: some View {
        DeviceSwitch(selection: Binding(get: { state.deviceScope }, set: { state.setDeviceScope($0) }))
            .padding(.trailing, 6)

        Button(action: { state.toggleGamesOnly() }) {
            IconView(.gamepad, size: 20, weight: 1.8, color: state.gamesOnly ? ThemeColors.accent : ThemeColors.textDim)
                .frame(width: 28, height: 28)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .help("Games only")

        Button(action: {
            state.showingDevicesSync = false
            state.showingSettings = true
        }) {
            IconView(.gear, size: 20, weight: 1.8, color: ThemeColors.textDim)
                .frame(width: 28, height: 28)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .help("Settings")
    }
}

/// This Mac or all devices, as two icons: one screen, and a screen with a phone.
struct DeviceSwitch: View {
    @Binding var selection: DeviceScope

    private static let one = SVGPath.parse("M4 4h16v12H4zM9 20h6M12 16v4")
    private static let several = SVGPath.parse("M12 15H2V4h16v4M7 19h5M16 11h6v9h-6z")

    var body: some View {
        HStack(spacing: 0) {
            half(.this, Self.one, "This Mac")
            half(.all, Self.several, "All devices")
        }
        .padding(2)
        .background(Capsule().fill(ThemeColors.surfaceActive))
        .overlay(Capsule().strokeBorder(ThemeColors.border, lineWidth: 1))
    }

    private func half(_ scope: DeviceScope, _ icon: Path, _ name: String) -> some View {
        let on = selection == scope
        let ink = on ? ThemeColors.textPrimary : ThemeColors.textMuted
        return Button(action: { if !on { selection = scope } }) {
            Canvas { ctx, size in
                let k = size.width / 24
                ctx.stroke(icon.applying(CGAffineTransform(scaleX: k, y: k)), with: .color(ink),
                           style: StrokeStyle(lineWidth: 1.9 * k, lineCap: .round, lineJoin: .round))
            }
            .frame(width: 16, height: 16)
            .frame(width: 32, height: 22)
            .background(Capsule().fill(on ? ThemeColors.surfaceRaised : .clear))
            .contentShape(Capsule())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .help(name)
        .accessibilityLabel(name)
        .accessibilityAddTraits(on ? .isSelected : [])
    }
}
