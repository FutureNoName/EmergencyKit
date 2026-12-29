# Changelog

Newest first:

1. **2026-12-29, three separate repositories:** EmergencyKit, EmailPinger and MailNetworkLab. The pinger can be used without the kit.
2. **2026-12-29, prepared for publication:** English throughout, no fixed paths.
3. **2026-12-29, folder for the Delta Chat server:** selectable instead of a fixed path.
4. **2026-12-16, restructuring:** same functions, new order. Based on the version of 2026-12-03.
5. **2026-12-03, automatic selection:** the new functions compared with the versions of October/November.

---

## 2026-12-29: Three separate repositories

- **EmergencyKit**, **EmailPinger** and **MailNetworkLab** are now repositories of their own, cloned next to each other. Each has its own `.gitignore` and README. EmailPinger and MailNetworkLab do not need the kit.
- **EmergencyKit** still uses `EmailPinger.Core`. If EmailPinger is missing, the build stops with a clear message.
- **EmergencyKit:** the documentation and this changelog are now in its repository. The overview and the README of the kit are one file.
- **All three:** build settings and package versions are now in the project files. `Directory.Build.props` and `Directory.Packages.props` are gone.

---

## 2026-12-29: Prepared for publication

- Output, comments, documentation and file names are now in English. Numbers in the output of EmergencyKit use a decimal point.
- **EmergencyKit:** `smoke-test` now needs `--account` and `--to` instead of sending to a fixed contact.
- **EmergencyKit:** without `--server`, `--server-folder` or `DELTACHAT_RPC_SERVER`, the system searches its `PATH` for the server. There is no fixed path any more. If the server cannot be started, the message says how to set it.
- **EmergencyKit:** in `lab-test --output`, the event sources are now called `Connection` and `Recipient`. In `lab-series` summaries, all headings and result names are English.
- Code style follows Microsoft's C# conventions: `s_` prefix for private static fields, explicit types where the type is not obvious, one member per line in object initializers. The behavior is unchanged.
- New documentation in `docs/`: usage, extending, architecture, and the result of the measurement series.

---

## 2026-12-29: Folder for the Delta Chat server

- **EmergencyKit:** new option `--server-folder <folder>` for all commands. Valid is the folder with `deltachat-rpc-server` or the folder that contains `node_modules`.
- **EmergencyKit:** `smoke-test` now also accepts `--server`.

---

## 2026-12-16: Restructuring

### Project structure
- The folders `src` and `tests` are gone. The project folders lie directly next to each `.slnx`, for example `EmailPinger.Core` and `EmailPinger.Core.Tests`.
- All three solutions lie in one folder `Notfallkoffer`, with an overview in `README.md` and this changelog.
- The second, identical copy of EmailPinger inside EmergencyKit is removed. EmergencyKit now references the EmailPinger folder next to it.
- The measurement plan `lab-series.json` is in `EmergencyKit/examples` instead of the source code.
- `accounts/` is in EmergencyKit's `.gitignore`, because it contains private keys.

### Architecture
- **EmergencyKit:** every command has its own class in `Cli/` (`CheckCommand`, `SendCommand`, `LabSetupCommand`, `LabTestCommand`, `LabSeriesCommand`, `SmokeTestCommand`). Before, this was spread over `Program.cs`, `KitCommands` and `LabTestCommand`.
- **EmergencyKit:** `KitComposition` is the one place where channels are registered. A new channel such as Matrix is added there in `BuildChannels`.
- **EmergencyKit:** `Lab` is split into `Measurement` (single measurement) and `Series` (measurement series). `MessageStates` now belongs to `DeltaChat`, because it is needed there.
- **EmergencyKit:** the path to the RPC server is only in `DeltaChatServerPath` instead of in two places.
- **MailNetworkLab:** the 328-line `Program.cs` is split into separate commands under `Commands/`. The rest is sorted into `Scenarios`, `Network`, `Servers`, `Probing` and `Logging`.
- **EmailPinger:** measuring (`Probing`) and interpreting (`Analysis`) are separate. The console is split into `Commands` and `Reporting`.
- The test folders largely follow the structure of the projects, the fakes are in `Fakes`.

### Code style
- Mostly one type per file, and the namespace matches the folder. 88 source files became 179, but most of them are shorter.
- Same `.editorconfig` in all three solutions, braces also for single-line `if`.
- Removed unnecessary `using` lines and sorted the rest.
- Consistently UTF-8 without BOM with LF.
- Like the others, EmergencyKit has a `Directory.Build.props` and central package versions. Warnings now count as errors there; the eleven existing ones are fixed.

### Changed behavior
- **`EmergencyKit` without a command no longer sends anything**, it shows the help. The old sequence is now called `smoke-test`. It prints less and reports a missing contact in a readable way.
- All commands are in one common help. Names and options of the other commands are unchanged.

### English help
The `--help` texts are English. The Delta Chat accounts are now in `accounts/` (not in Git).

### Fixes for Windows
- **MailNetworkLab:** the test certificate is reloaded after it is created. Otherwise Windows cannot use the key of a freshly created certificate for a TLS server, and both the test path and the control path fail.
- **EmergencyKit:** communication with the Delta Chat server always uses UTF-8, so that umlauts in names are correct.
- Checked on Linux. The test on a Windows computer is still pending.

### Removed
- Unused method `GetBackupFilePath` with a fixed path, and the commented-out backup import.
- Unused fields of the Delta Chat contact. The class `Result` is now called `Contact`.
- The empty test `UnitTest1`.

### When switching over
- Paths such as `src/EmailPinger.Cli` are now `EmailPinger.Cli`. READMEs, CI and scripts are adapted.
- Projects that use `EmailPinger.Core` need the namespace `EmailPinger.Core.Analysis` for `Diagnosis` and `FailureClass`.

---

## 2026-12-03: Automatic selection

Compared with the versions of October (EmergencyKit) and November (EmailPinger, MailNetworkLab).

### Features

**EmergencyKit**
- `check` measures internet, DNS and the local network and rates every channel as likely, possible or unlikely, with reasons.
- `send` tries the channels that can send in the order of their rating, verifies the delivery and otherwise names alternatives.
- Catalog `channels.json` for Matrix, Briar, Meshtastic and another Delta Chat path. These are rated and suggested, but not used for sending.
- `lab-setup`, `lab-test` and `lab-series` measure Delta Chat under controlled faults, the series with control runs and a summary.

**EmailPinger**
- `analyze` compares a target with a control path and names possible causes, sorted by how specific they are.
- Failure classes according to OONI: DNS, TCP, TLS and mail protocol.
- Checks through a SOCKS5 proxy, with a chosen DNS server and with a fixed test certificate.
- The output shows phase, total time and single times.

**MailNetworkLab**
- `proxy`: real mail programs such as Delta Chat run through the lab and can be disturbed deliberately.
- Local mail servers (Postfix and Dovecot, Linux) for two test providers.
- 13 new kinds of faults, including TLS abort, empty DNS answer, rejection by keyword and silent discarding.
- Change values of rules while running (`set ID VALUE`, `--value`).

### Architecture
- Common interfaces for channels: `IMessagingChannel` can send, catalog entries are only rated.
- The sequence measure, rate, send, verify is in `DeliveryPipeline`, independent of the single channel.
- EmergencyKit uses EmailPinger to rate Delta Chat.
- The RPC connection to Delta Chat handles several requests at the same time and also reads events.

### Improvements
- EmailPinger connects to exactly the addresses that the DNS lookup returned. DNS has its own deadline.
- The mail relay in the lab no longer retries permanently rejected mails (5xx).

### Tests
- EmergencyKit: from one empty test to 74 test cases.
- MailNetworkLab: from 14 to 38 test cases.
- EmailPinger: new tests for diagnosis, failure classes and SOCKS5.

---

## Open
- Only Delta Chat can send. Automatic switching needs a second channel that can send.
- Briar already counts as "likely" if the computer is on any network. For distant contacts this is too optimistic.
- If a server and port appear twice in the EmailPinger configuration, only the first entry is checked.
