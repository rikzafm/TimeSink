import AppKit
@preconcurrency import UserNotifications
import TimeSinkCore

/// Shows dailies notifications and hears when one is clicked. Without an app bundle (`swift run`, tests) there is no
/// notification center, and asking for it would end the process, so everything here does nothing.
@MainActor
final class DailiesNotifier: NSObject, UNUserNotificationCenterDelegate {
    private let center: UNUserNotificationCenter?
    private(set) var access: NotificationAccess = .unavailable

    var onAccessChanged: ((NotificationAccess) -> Void)?
    var onClicked: (() -> Void)?

    override init() {
        let isBundled = Bundle.main.bundleIdentifier != nil && Bundle.main.bundleURL.pathExtension == "app"
        center = isBundled ? .current() : nil
        super.init()
        // Set before the app has finished starting, or a click that starts it is lost.
        center?.delegate = self
    }

    func readAccess() {
        center?.getNotificationSettings { @Sendable [weak self] settings in
            let status = settings.authorizationStatus
            Task { @MainActor [weak self] in self?.set(status) }
        }
    }

    /// Asks once: macOS shows its question only while the user has not answered it.
    func ask() {
        guard let center, access != .allowed, access != .refused else { return }
        center.requestAuthorization(options: [.alert]) { @Sendable [weak self] _, error in
            if let error { NSLog("Notification permission: \(error.localizedDescription)") }
            Task { @MainActor [weak self] in self?.readAccess() }
        }
    }

    func show(_ notice: DailyNotice) {
        guard let center else { return }
        let content = UNMutableNotificationContent()
        content.title = notice.title
        content.body = notice.body
        // Only the newest one is worth keeping in Notification Center.
        center.removeAllDeliveredNotifications()
        center.add(UNNotificationRequest(identifier: "dailies.\(UUID().uuidString)", content: content, trigger: nil)) { @Sendable error in
            if let error { NSLog("Failed to show a dailies notification: \(error.localizedDescription)") }
        }
    }

    private func set(_ status: UNAuthorizationStatus) {
        let new: NotificationAccess = switch status {
        case .denied: .refused
        case .notDetermined: .notAsked
        default: .allowed
        }
        guard new != access else { return }
        access = new
        onAccessChanged?(new)
    }

    /// The page of System Settings with TimeSink's notifications.
    static func openSystemSettings() {
        let id = Bundle.main.bundleIdentifier ?? "com.timesink.mac"
        if let url = URL(string: "x-apple.systempreferences:com.apple.Notifications-Settings.extension?id=\(id)") { NSWorkspace.shared.open(url) }
    }

    // MARK: - UNUserNotificationCenterDelegate

    /// Also shown while the popover is open.
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                            withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void) {
        completionHandler([.banner, .list])
    }

    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                            withCompletionHandler completionHandler: @escaping () -> Void) {
        if response.actionIdentifier == UNNotificationDefaultActionIdentifier {
            Task { @MainActor [weak self] in self?.onClicked?() }
        }
        completionHandler()
    }
}
