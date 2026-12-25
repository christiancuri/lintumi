import AppKit
import LintumiKit
import UserNotifications

enum NotificationAccess: Equatable { case unknown, allowed, refused }

/// What the user did with a notification.
struct NotificationAnswer {
    enum Kind { case open, read, reply(String) }

    var kind: Kind
    var noteID: String
    var conversationID: String
}

/// The notifications of the system, or the ones the demo pretends to show.
@MainActor
protocol Notifier: AnyObject {
    var onAnswer: (NotificationAnswer) -> Void { get set }
    /// Asks the user the first time. After that it only says what the answer was.
    func ask() async -> NotificationAccess
    func access() async -> NotificationAccess
    func show(_ note: TextNote)
    func remove(_ ids: Set<String>)
    func removeAll()
    /// What is still in the notification center, also from before the app was opened.
    func shown() async -> Set<String>
    /// The buttons, in the language of the app.
    func updateButtons()
}

/// The texts in them go nowhere but to this Mac's notification center.
final class SystemNotifier: NSObject, Notifier, UNUserNotificationCenterDelegate {
    private enum Category { static let text = "text", noReply = "text-no-reply" }
    private enum Action { static let reply = "reply", read = "read" }

    var onAnswer: (NotificationAnswer) -> Void = { _ in }
    private let center = UNUserNotificationCenter.current()

    override init() {
        super.init()
        center.delegate = self
        updateButtons()
    }

    func ask() async -> NotificationAccess {
        // Refused or not, the settings say it.
        _ = try? await center.requestAuthorization(options: [.alert, .sound])
        return await access()
    }

    func access() async -> NotificationAccess {
        switch await center.notificationSettings().authorizationStatus {
        case .authorized, .provisional: .allowed
        case .denied: .refused
        default: .unknown
        }
    }

    func show(_ note: TextNote) {
        let content = UNMutableNotificationContent()
        content.title = note.title
        content.subtitle = note.subtitle
        content.body = note.body
        content.sound = note.playsSound ? .default : nil
        if let conversation = note.conversationID {
            content.threadIdentifier = conversation
            content.categoryIdentifier = note.canReply ? Category.text : Category.noReply
        }
        center.add(UNNotificationRequest(identifier: note.id, content: content, trigger: nil)) { error in
            if let error { log.notice("notification not shown: \(String(describing: type(of: error)), privacy: .public)") }
        }
    }

    func remove(_ ids: Set<String>) { center.removeDeliveredNotifications(withIdentifiers: Array(ids)) }

    func removeAll() { center.removeAllDeliveredNotifications() }

    func shown() async -> Set<String> { await Set(center.deliveredNotifications().map(\.request.identifier)) }

    func updateButtons() {
        // Not from the lock screen: anybody could answer in the user's name.
        let read = UNNotificationAction(identifier: Action.read, title: L("Mark as read"), options: .authenticationRequired)
        let reply = UNTextInputNotificationAction(
            identifier: Action.reply, title: L("Reply"), options: .authenticationRequired, textInputButtonTitle: L("Send"), textInputPlaceholder: L("Message")
        )
        center.setNotificationCategories([
            UNNotificationCategory(identifier: Category.text, actions: [reply, read], intentIdentifiers: []),
            UNNotificationCategory(identifier: Category.noReply, actions: [read], intentIdentifiers: []),
        ])
    }

    // MARK: - UNUserNotificationCenterDelegate

    /// The app may be in front with another conversation open.
    nonisolated func userNotificationCenter(
        _ center: UNUserNotificationCenter, willPresent notification: UNNotification
    ) async -> UNNotificationPresentationOptions { [.banner, .list, .sound] }

    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse) async {
        let kind: NotificationAnswer.Kind
        switch response.actionIdentifier {
        case UNNotificationDefaultActionIdentifier: kind = .open
        case Action.read: kind = .read
        case Action.reply: kind = .reply((response as? UNTextInputNotificationResponse)?.userText ?? "")
        default: return
        }
        let request = response.notification.request
        let answer = NotificationAnswer(kind: kind, noteID: request.identifier, conversationID: request.content.threadIdentifier)
        await MainActor.run { onAnswer(answer) }
    }
}
