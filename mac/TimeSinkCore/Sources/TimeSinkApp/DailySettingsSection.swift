import SwiftUI
import TimeSinkCore

/// The DAILIES section of App settings, shown only while the app's type is Gacha.
struct DailySettingsSection: View {
    @ObservedObject var state: AppState
    let appId: Int64

    @State private var setup = DailySetup(resetMinute: nil)
    @State private var text = ""
    @FocusState private var focused: Bool

    /// The field holds something that is not a time.
    private var isInvalid: Bool { !text.trimmingCharacters(in: .whitespaces).isEmpty && ResetTime.parse(text) == nil }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("DAILIES").caps(10).padding(.horizontal, 4)
            VStack(spacing: 0) {
                row("Track dailies", "Shows on Today and in reminders") {
                    TSSwitch(isOn: Binding(get: { setup.enabled }, set: { on in save { $0.enabled = on } }))
                        .accessibilityLabel("Track dailies")
                        .accessibilityValue(setup.enabled ? "On" : "Off")
                }
                Group {
                    row("Resets every day at", hint, hintColor: isInvalid ? ThemeColors.warning : ThemeColors.textMuted, divider: true) { timeField }
                    row("Counts as done when", setup.rule == .open ? "Detected when it starts" : "Detected while you play", divider: true) { ruleMenu }
                }
                .disabled(!setup.enabled)
                .opacity(setup.enabled ? 1 : 0.6) // disabled controls dim themselves too
            }
            .card()
        }
        .onAppear(perform: load)
        .onChange(of: focused) { _, now in
            if now {
                state.restoreFocusedField = {
                    text = shown(setup.resetMinute)
                    focused = false
                }
            } else {
                state.restoreFocusedField = nil
                commit()
            }
        }
        .onChange(of: state.dailies) {
            if !focused, let stored = state.dailySetup(appId: appId), stored != setup { load() }
        }
        .onDisappear {
            state.restoreFocusedField = nil
            commit()
        }
    }

    private var hint: String {
        if isInvalid { return "Type a time like \(ResetTime.format(180))" }
        guard let minute = setup.resetMinute else { return "Set the time this game resets" }
        return "Your time · in \(ResetTime.countdown(ResetTime.next(minute, nowUtc: state.liveNowUtc, zone: .current) - state.liveNowUtc))"
    }

    private func row<Trailing: View>(_ title: String, _ sub: String, hintColor: Color = ThemeColors.textMuted, divider: Bool = false, @ViewBuilder trailing: () -> Trailing) -> some View {
        HStack(spacing: 10) {
            VStack(alignment: .leading, spacing: 1) {
                Text(title)
                    .font(.system(size: 13))
                    .foregroundColor(ThemeColors.textPrimary)
                Text(sub)
                    .font(.system(size: 11))
                    .foregroundColor(hintColor)
                    .lineLimit(1)
            }
            Spacer(minLength: 0)
            trailing()
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 6)
        .frame(minHeight: 46)
        .topRule(divider ? ThemeColors.borderSubtle : .clear)
    }

    private var timeField: some View {
        HStack(spacing: 0) {
            hourButton(.minus, "One hour earlier", -1)
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .font(.system(size: 12, weight: .semibold))
                .foregroundColor(ThemeColors.textPrimary)
                .multilineTextAlignment(.center)
                .frame(width: 60, height: 24)
                .focused($focused)
                .onSubmit(commit)
                .accessibilityLabel("Daily reset, your local time")
            hourButton(.plus, "One hour later", 1)
        }
        .background(RoundedRectangle(cornerRadius: 6).fill(ThemeColors.background))
        .overlay(RoundedRectangle(cornerRadius: 6).strokeBorder(isInvalid ? ThemeColors.warning : ThemeColors.borderSubtle, lineWidth: 1))
    }

    private func hourButton(_ sign: StrokeMark.Kind, _ label: String, _ hours: Int) -> some View {
        // Steps from what the field shows, typed or stored.
        let minute = ResetTime.parse(text)
        return Button(action: {
            guard let minute else { return }
            let shifted = ResetTime.shift(minute, hours: hours)
            text = shown(shifted)
            save { $0.resetMinute = shifted }
        }) {
            StrokeMark(kind: sign, color: minute == nil ? ThemeColors.textDisabled : ThemeColors.textDim)
                .frame(width: 28, height: 24)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(minute == nil)
        .clickableCursor(minute != nil && setup.enabled)
        .accessibilityLabel(label)
    }

    private var ruleMenu: some View {
        Menu {
            ForEach(DoneRule.allCases, id: \.self) { rule in
                Button(action: { save { $0.rule = rule } }) {
                    HStack {
                        Text(Self.name(rule))
                        if setup.rule == rule { Image(systemName: "checkmark") }
                    }
                }
            }
        } label: {
            Text(Self.name(setup.rule))
                .font(.system(size: 12, weight: .medium))
                .foregroundColor(ThemeColors.textPrimary)
        }
        .menuStyle(.borderlessButton)
        .fixedSize()
        .clickableCursor(setup.enabled)
        .accessibilityLabel("Counts as done when")
        .accessibilityValue(Self.name(setup.rule))
    }

    private static func name(_ rule: DoneRule) -> String { rule == .open ? "I open it" : "I play 10 min" }

    private func shown(_ minute: Int?) -> String { minute.map(ResetTime.format) ?? "" }

    private func load() {
        setup = state.dailySetup(appId: appId) ?? DailySetup(resetMinute: nil)
        text = shown(setup.resetMinute)
    }

    /// Saves a valid typed time and redraws it. Anything else stays in the field with its hint and is never stored.
    private func commit() {
        if text.trimmingCharacters(in: .whitespaces).isEmpty { text = shown(setup.resetMinute) }
        guard let minute = ResetTime.parse(text) else { return }
        text = shown(minute)
        if minute != setup.resetMinute { save { $0.resetMinute = minute } }
    }

    private func save(_ change: (inout DailySetup) -> Void) {
        // From what is stored now, so a change synced in meanwhile is not undone.
        setup = state.dailySetup(appId: appId) ?? setup
        change(&setup)
        state.saveDaily(appId: appId, setup)
    }
}
