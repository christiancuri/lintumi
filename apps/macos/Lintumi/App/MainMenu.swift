import AppKit

/// The menu bar of the app while a window is open. Without an Edit menu, not even paste would work.
@MainActor
enum MainMenu {
    static func install(target: AppDelegate) {
        let menu = NSMenu()
        add(to: menu, "lintumi", [
            item(L("About lintumi"), #selector(NSApplication.orderFrontStandardAboutPanel(_:))),
            .separator(),
            item(L("Settings…"), #selector(AppDelegate.openSettings), ",", target: target),
            .separator(),
            item(L("Hide lintumi"), #selector(NSApplication.hide(_:)), "h"),
            item(L("Quit lintumi"), #selector(NSApplication.terminate(_:)), "q"),
        ])
        add(to: menu, L("File"), [
            item(L("New text"), #selector(AppDelegate.newText), "n", target: target),
            item(L("Search"), #selector(AppDelegate.search), "k", target: target),
            .separator(),
            item(L("Close"), #selector(NSWindow.performClose(_:)), "w"),
        ])
        add(to: menu, L("Edit"), [
            item(L("Undo"), Selector(("undo:")), "z"),
            item(L("Redo"), Selector(("redo:")), "Z"),
            .separator(),
            item(L("Cut"), #selector(NSText.cut(_:)), "x"),
            item(L("Copy"), #selector(NSText.copy(_:)), "c"),
            item(L("Paste"), #selector(NSText.paste(_:)), "v"),
            item(L("Select all"), #selector(NSText.selectAll(_:)), "a"),
        ])
        let window = add(to: menu, L("Window"), [
            item(L("Minimize"), #selector(NSWindow.performMiniaturize(_:)), "m"),
            item(L("Messages"), #selector(AppDelegate.openMain), "0", target: target),
        ])
        NSApp.mainMenu = menu
        NSApp.windowsMenu = window
    }

    @discardableResult
    private static func add(to menu: NSMenu, _ title: String, _ items: [NSMenuItem]) -> NSMenu {
        let submenu = NSMenu(title: title)
        submenu.items = items
        let holder = NSMenuItem(title: title, action: nil, keyEquivalent: "")
        holder.submenu = submenu
        menu.addItem(holder)
        return submenu
    }

    private static func item(_ title: String, _ action: Selector, _ key: String = "", target: AnyObject? = nil) -> NSMenuItem {
        let item = NSMenuItem(title: title, action: action, keyEquivalent: key)
        item.target = target
        return item
    }
}
