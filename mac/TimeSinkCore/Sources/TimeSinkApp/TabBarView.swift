import SwiftUI

public struct TabBarView: View {
    @ObservedObject var state: AppState
    let tab: AppTab?
    /// Shares the whole width; otherwise each tab is as wide as its name, to stand beside the buttons.
    let spread: Bool

    public init(state: AppState, tab: AppTab? = nil, spread: Bool) {
        self.state = state
        self.tab = tab
        self.spread = spread
    }

    public var body: some View {
        HStack(spacing: 0) {
            ForEach(AppTab.allCases) { tab in
                let selected = (self.tab ?? state.selectedTab) == tab
                Button(action: {
                    state.selectedTab = tab
                    state.refresh()
                }) {
                    Text(tab.rawValue)
                        .font(.system(size: spread ? 15 : 13, weight: selected ? .semibold : .regular))
                        .foregroundColor(selected ? ThemeColors.accent : ThemeColors.textMuted)
                        .fixedSize()
                        .padding(.horizontal, spread ? 0 : 7)
                        .frame(maxWidth: spread ? .infinity : nil)
                        .frame(height: spread ? 40 : 47)
                        .overlay(Rectangle().fill(selected ? ThemeColors.accent : .clear).frame(height: 2), alignment: .bottom)
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .clickableCursor()
            }
        }
    }
}
