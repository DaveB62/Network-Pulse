# Network Pulse

Network Pulse is a Windows desktop widget for checking internet connectivity and watching upload and download rates.

On 64-bit Windows with .NET Framework 4.8, run `build.cmd` in the project folder, then double-click `NetworkPulse.exe`. No installer is needed. The widget starts monitoring immediately. Drag the header to move it on your primary screen.

- Choose Details to see session totals, recent successful checks, history and settings. Hover over the totals for combined usage.
- The line below the status shows the Windows internet connection profile and monitored adapters. Hover for the full name. Windows may report a VPN profile or just the adapter name. Profile names are displayed only and do not go into the event log.
- The double arrow toggles slim mode. The cross, minus button, Alt+F4 and Escape minimise to the turquoise pulse icon near the clock. Click the icon or open NetworkPulse.exe again to restore the window. Right-click the icon and choose Exit Network Pulse to quit.
- Green shows downloads and blue shows uploads on the graph. It rescales to the highest rate over the last 60 samples. Hover for the scale. Rates use decimal KB and MB. A quiet graph with a recent successful check means the connection can still reach the check service.
- Check now requests a fresh check. Data saver spaces checks 60 seconds apart, including retries. Alerts use Windows tray notifications after 30 seconds of persistent trouble and on recovery.

## Startup and recovery in v1.2

To opt in, run setup-recovery.cmd after building in a permanent folder. It registers a sign-in command and a Windows scheduled task for unlock and resume under your account. An existing widget stays in its current view. After an explicit exit the next unlock, resume or sign-in can start the app again. To disable recovery, disable the NetworkPulse-Recovery task for your account in Task Scheduler. Sign-in startup can be disabled separately under Settings > Apps > Startup.

History records the launch reason and clean exits. An abrupt termination may leave no exit entry.

## App usage

Hover over an app name to see the executable or Windows package label. Known desktop and packaged versions of the same app are grouped together. Network tunnels and Windows services may carry traffic for multiple programs. Windows sometimes reports bytes without an app identity.

Open Details and choose Apps or History. The compact and slim views keep their original layout. Apps ranks downloads plus uploads for the current Windows internet profile. Choose 1 minute, 5 minutes, 1 hour or Session. Session covers the current profile since launch, even if you have used other networks. The adapter totals above cover all monitored connections.

The list checks Windows every 10 seconds while visible. Windows supplies delayed batches. The timestamp marks the first read or the last observed change in totals. Short windows may be empty between batches. Percentages use the sum of reported app bytes, which can differ from the adapter totals. Similar executable names are grouped together. Some services share an executable. Unrecognised entries appear under Other / unidentified. No app usage is saved to disk by Network Pulse.

The optional app warning checks five-minute usage once a minute, including in the tray. It requires at least 5 MB from one identified app and a share of at least 70%. Windows can show one warning every 15 minutes. This setting is separate from connection alerts.

## Reading the status

Online means an HTTPS check succeeded. Slow means the successful request took at least one second. The time includes connection setup and may reflect a slow proxy or endpoint. Unstable means at least two of the latest four checks failed before a success. The details panel counts up to 12 checks on the current connection.

A failed check shows Checking while the app retries. After three failures, No response means checks worked earlier and have stopped. Unverified means no check has succeeded yet. Check sign-in suggests a possible redirect or unexpected page. Network policies can block these checks even when other sites work. Disconnected means the app found no eligible adapter.

## Traffic and privacy

The app samples Windows adapter totals every second and adds traffic across eligible physical adapters. It filters common virtual adapters by name and uses a gateway adapter as a fallback. This estimate includes local traffic and monitoring overhead. VPNs, multiple connections and unrecognised virtual adapters can affect totals. Session totals start at launch and continue across network changes.

The app sends HTTPS HEAD requests to www.microsoft.com and uses www.google.com/generate_204 as an alternative. It tries the last successful service first. Normal checks wait 15 seconds after completion, retries 5 seconds, then 10 seconds after three failures. Network changes prompt a fresh check. It sends no traffic logs to these services.

The latest 200 events including adapter names and the window preferences are stored in events.txt and preferences.txt under %LOCALAPPDATA%\NetworkPulse. No packet contents are recorded.

## Building

Run build.cmd from Command Prompt. Close the widget before replacing an existing executable. Run build.cmd test for the local checks and sample renderings. Add live to include HTTPS and the temporary Windows widget smoke test.
