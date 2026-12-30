import SwiftUI
import TimeSinkCore

/// Which of the two looks the preview page is choosing.
public enum LookSetting: Sendable { case todayLayout, header }

/// The "Today layout" and "Header" pages: the options over the real popover, scaled down, with the user's own data. Choosing an
/// option only previews it; Apply saves the setting. The preview keeps the other of the two settings as it is.
struct LookPickerView: View {
    @ObservedObject var state: AppState
    let setting: LookSetting
    @State private var layout: TodayLayout
    @State private var header: HeaderStyle

    private static let scale: CGFloat = 0.72

    init(state: AppState, setting: LookSetting) {
        self.state = state
        self.setting = setting
        _layout = State(initialValue: state.todayLayout)
        _header = State(initialValue: state.headerStyle)
    }

    private var changed: Bool { layout != state.todayLayout || header != state.headerStyle }
    private var about: String { (changed ? "" : "In use · ") + (setting == .todayLayout ? layout.about : header.about) }

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: 6) {
                Button(action: { state.lookPicker = nil }) {
                    HStack(spacing: 4) {
                        Text("‹").font(.system(size: 16))
                        Text("Settings").font(.system(size: 13))
                    }
                    .foregroundColor(ThemeColors.accent)
                    .padding(.horizontal, 8)
                    .frame(height: 28)
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .clickableCursor()

                Text(setting == .todayLayout ? "Today layout" : "Header")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundColor(ThemeColors.textPrimary)
                    .frame(maxWidth: .infinity)
                    .padding(.trailing, 76)
            }
            .padding(.horizontal, 10)
            .frame(height: 44)
            .bottomRule()

            VStack(spacing: 0) {
                HStack(spacing: 4) {
                    if setting == .todayLayout {
                        ForEach(TodayLayout.allCases, id: \.self) { l in chip(l.label, on: l == layout) { layout = l } }
                    } else {
                        ForEach(HeaderStyle.allCases, id: \.self) { h in chip(h.label, on: h == header) { header = h } }
                    }
                }
                Text(about)
                    .font(.system(size: 11))
                    .foregroundColor(ThemeColors.textMuted)
                    .padding(.top, 5)
                    .padding(.bottom, 8)

                ShellPreview(state: state, layout: layout, header: header)
                    .scaleEffect(Self.scale, anchor: .topLeading)
                    .frame(width: 400 * Self.scale, height: 640 * Self.scale, alignment: .topLeading)

                HStack(spacing: 8) {
                    button("Reset", primary: false, enabled: true) {
                        if setting == .todayLayout { layout = .classic } else { header = .twoRows }
                    }
                    button("Apply", primary: true, enabled: changed) { state.setLook(layout: layout, header: header) }
                }
                .padding(.top, 10)
            }
            .padding(.horizontal, 16)
            .padding(.top, 10)
            Spacer(minLength: 0)
        }
        .frame(width: 400, height: 640)
        .background(ThemeColors.background)
    }

    private func chip(_ label: String, on: Bool, _ choose: @escaping () -> Void) -> some View {
        Button(action: choose) {
            Text(label)
                .font(.system(size: 11, weight: .medium))
                .foregroundColor(on ? ThemeColors.onAccent : ThemeColors.textDim)
                .fixedSize()
                .padding(.horizontal, 9)
                .padding(.vertical, 5)
                .background(RoundedRectangle(cornerRadius: 8).fill(on ? ThemeColors.accent : .clear))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .accessibilityAddTraits(on ? .isSelected : [])
    }

    private func button(_ label: String, primary: Bool, enabled: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(label)
                .font(.system(size: 13, weight: primary ? .semibold : .medium))
                .foregroundColor(primary ? ThemeColors.onAccent : ThemeColors.textPrimary)
                .padding(.horizontal, 18)
                .frame(maxWidth: primary ? .infinity : nil)
                .frame(height: 32)
                .background(RoundedRectangle(cornerRadius: 8).fill(primary ? ThemeColors.accent : ThemeColors.surface))
                .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(primary ? .clear : ThemeColors.border, lineWidth: 1))
                .opacity(enabled ? 1 : 0.45)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!enabled)
        .clickableCursor(enabled)
    }
}

/// The popover's Today tab as it would look in a layout and header that are not applied yet. For looking at only.
struct ShellPreview: View {
    @ObservedObject var state: AppState
    let layout: TodayLayout
    let header: HeaderStyle

    var body: some View {
        VStack(spacing: 0) {
            HeaderView(state: state, style: header, tab: .today)
            TodayTabView(state: state, previewing: layout)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            FooterView(state: state, showsTitle: header == .oneRow)
        }
        .frame(width: 400, height: 640)
        .background(ThemeColors.background)
        .overlay(Rectangle().strokeBorder(ThemeColors.border, lineWidth: 1))
        .font(.system(size: 12).monospacedDigit())
        .allowsHitTesting(false)
        .accessibilityHidden(true)
        .onAppear { state.refresh(.today) } // Settings may stand over another tab, which leaves Today without data
    }
}
