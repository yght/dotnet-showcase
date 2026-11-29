# Desktop and communication evaluation — Yousof

Reviewed 2026-11-29. These are design notes, not implemented desktop applications.

| Topic | Candidate use | Evaluation needed before adoption |
|---|---|---|
| Qt Bridge for C# | Keep domain logic in C# and build a Qt Quick/QML desktop interface | Native packaging, QML skills, supported OS versions, accessibility, licensing and beta API changes |
| Microsoft.UI.Reactor | C#-first state-driven views over WinUI for a Windows client | Preview API stability, Windows packaging, keyboard/screen-reader behavior and interoperability with existing XAML |
| Service-oriented communication | Explicit contracts across independently deployed systems | Authentication, timeouts, versioning, serialization and failure semantics |
| Distributed-object communication | Maintaining an existing remote-object integration | Avoid pretending a remote call has local latency or local failure semantics; isolate compatibility behind an adapter |

For this repository, HTTP contracts remain the API boundary. A future desktop
client should reuse DTOs and domain rules, not copy the persistence implementation.
Neither UI option is automatically justified by being newer. A small vertical
slice should measure startup, memory, rendering behavior and accessibility on
the target hardware before selection.

WCF supports multiple message patterns and transports; transport selection does
not remove distributed-systems failure modes. An older ASMX or Remoting system
requires an explicit compatibility/migration assessment, not a mechanical rename
to a new framework. This repository adds no WCF or Remoting runtime dependency.

Sources:
- [Qt Bridge introduction and beta status](https://doc.qt.io/qtbridge-csharp/introduction.html)
- [Microsoft.UI.Reactor experimental repository](https://github.com/microsoft/microsoft-ui-reactor)
- [Microsoft WCF overview](https://learn.microsoft.com/en-us/dotnet/framework/wcf/whats-wcf)
