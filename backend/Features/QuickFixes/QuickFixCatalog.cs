using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.QuickFixes;

public sealed record QuickFix(string Key, TicketCategory Category, string Title, IReadOnlyList<string> Steps);

/// <summary>A small fixed knowledge list shown before an employee files a ticket. There is no admin editing by design.</summary>
public static class QuickFixCatalog
{
    public static readonly IReadOnlyList<QuickFix> All =
    [
        new("laptop-wont-start", TicketCategory.Hardware, "Laptop will not turn on",
            ["Plug the charger in and wait 10 minutes, even if no light shows.", "Hold the power button for 15 seconds, release it, then press it once.", "Try a different wall socket and unplug docks, USB drives, and monitors."]),
        new("screen-or-dock-blank", TicketCategory.Hardware, "External monitor stays black",
            ["Check that the monitor is on and set to the right input.", "Unplug the video cable at both ends and plug it back in firmly.", "Press Windows + P and choose Extend or Duplicate."]),
        new("keyboard-mouse-dead", TicketCategory.Hardware, "Keyboard or mouse stopped responding",
            ["Replace the batteries or charge the device.", "Plug the USB receiver into a different port.", "Restart the computer and test again."]),

        new("app-keeps-crashing", TicketCategory.Software, "An app keeps crashing or freezing",
            ["Save your work, close the app fully, and open it again.", "Restart the computer to clear stuck background processes.", "Check for pending updates for the app and install them."]),
        new("install-request", TicketCategory.Software, "I need an app installed",
            ["Open the company software portal and look for the app first.", "If it is listed, choose Install and wait for the confirmation.", "If it is missing, report it here and name the app and what you need it for."]),
        new("slow-computer", TicketCategory.Software, "My computer is very slow",
            ["Close browser tabs and apps you are not using.", "Restart the computer, because many problems clear after a restart.", "Make sure at least 10 percent of your disk is free."]),

        new("forgot-password", TicketCategory.AccountAccess, "I forgot my password or I am locked out",
            ["Use the Forgot password link on the sign-in page.", "Wait 15 minutes if the account says it is locked, then try once more.", "Remove old saved passwords from your phone, because they can re-lock the account."]),
        new("shared-folder-access", TicketCategory.AccountAccess, "I cannot open a shared folder",
            ["Check that you are signed in with your work account.", "Ask the folder owner to confirm that your name is on the access list.", "Sign out and back in after access is granted."]),
        new("mfa-code-problem", TicketCategory.AccountAccess, "My sign-in code does not work",
            ["Check that the time on your phone is set to automatic.", "Wait for the next code and type it without spaces.", "Make sure you are using the authenticator entry for your work account."]),

        new("wifi-keeps-dropping", TicketCategory.Network, "Wi-Fi keeps disconnecting",
            ["Turn Wi-Fi off and on again.", "Forget the network and reconnect with your work credentials.", "Move closer to an access point and check if others nearby have the same problem."]),
        new("vpn-wont-connect", TicketCategory.Network, "VPN will not connect",
            ["Check that your home internet works in a browser.", "Quit the VPN app completely and open it again.", "Restart your router if other sites are also slow."]),
        new("no-internet", TicketCategory.Network, "No internet at my desk",
            ["Check the cable at both ends if you use a wired connection.", "Restart the computer.", "Ask a neighbour if they can reach the internet, then tell us how many people are affected."]),

        new("printer-offline", TicketCategory.Printer, "Printer shows as offline",
            ["Check that the printer is on and shows no error on its screen.", "Set the printer as default and cancel any stuck jobs in the queue.", "Restart the printer and wait one minute before printing again."]),
        new("paper-jam", TicketCategory.Printer, "Paper jam",
            ["Turn the printer off and open every tray and door shown on the screen.", "Pull the paper out gently in the direction of the paper path.", "Fan the paper in the tray before loading it again."]),
        new("faded-prints", TicketCategory.Printer, "Prints are faded or streaky",
            ["Run the cleaning cycle from the printer menu.", "Take out the toner cartridge and rock it gently from side to side.", "Print a test page to check the result."]),

        new("something-else", TicketCategory.Other, "Something else is not working",
            ["Write down exactly what you did and what you saw instead.", "Restart the device once and try again.", "If it still fails, report it and add a photo or the exact error message."]),
        new("how-do-i", TicketCategory.Other, "I need help doing something",
            ["Search the company intranet for the topic first.", "Ask a teammate who does the same task.", "If neither helps, report it and tell us what you are trying to get done."])
    ];

    public static QuickFix? Find(string key) => All.FirstOrDefault(item => item.Key == key);
}
