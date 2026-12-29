# Extending

| You want to | Needs code? | Section |
|---|---|---|
| describe another tool, e.g. Signal | no | [1](#1-describe-a-tool) |
| let the kit send over another tool | yes, one class | [2](#2-add-a-channel-that-can-send) |
| measure something new, e.g. Tor | yes, one class | [3](#3-add-a-measurement) |
| check other mail servers | no | [4](#4-check-other-mail-servers) |
| recognize a new kind of error | yes, a few lines | [5](#5-add-a-diagnosis) |
| add a measurement scenario | no | [6](#6-add-a-measurement-scenario) |
| add a command | yes, one class | [7](#7-add-a-command) |

All code in sections 2 and 3 was built and tested with this version of the project. It is not part of the program, so you can follow the steps yourself.

Sections 4 and 5 change EmailPinger, which is a [separate repository](../README.md#get-started). Commit such changes there.

**Before you start:**

```powershell
cd EmergencyKit
dotnet test EmergencyKit.slnx                                 # 82 tests
cd ../EmailPinger
dotnet test --project EmailPinger.Core.Tests                  # 48 tests, no network needed
```

---

# 1. Describe a tool

The file `EmergencyKit/channels.json` lists tools that the kit cannot operate but can rate and suggest. Add an entry:

```json
{
  "id": "signal",
  "displayName": "Signal",
  "summary": "Send the message to the contact with Signal.",
  "paths": [ { "name": "Internet", "requires": [ "internet", "endpoint" ] } ],
  "prerequisites": [ "Both sides have Signal installed" ],
  "endpoints": [ "chat.signal.org:443" ],
  "moreInformation": "https://signal.org/"
}
```

| Field | Required | Meaning |
|---|---|---|
| `id` | yes | unique, lower-case |
| `displayName` | yes | name in the output |
| `summary` | yes | what the user has to do |
| `paths` | yes | ways the tool can work, at least one. One working path is enough |
| `paths[].requires` | yes | facts this path needs, all of them |
| `prerequisites` | no | what the kit cannot measure; it is shown to the user |
| `endpoints` | no | servers as `host:port`; at least one must accept a connection for the fact `endpoint` |
| `moreInformation` | no | link |

Allowed facts: `internet`, `dns`, `local-network`, `bluetooth`, `tor`, `lora-radio`, `endpoint`.

How the rating is calculated:

| Facts of a path | Rating of the path |
|---|---|
| all `yes` | likely |
| at least one `no` | unlikely |
| otherwise | possible |

The best path decides. The file is checked at the start: unknown facts, misspelled fields, duplicate or upper-case IDs stop the program with a message.

The file is copied next to the program during the build. To try a change without building, use `--catalog <file>`.

---

# 2. Add a channel that can send

A channel that can send implements the interface `IMessagingChannel`. It answers three questions:

| Method | Question | Must |
|---|---|---|
| `AssessAsync` | How promising is it now? | return a rating **with reasons**, send nothing |
| `SendAsync` | Hand over the message | return a reference with which the message can be found again |
| `GetStateAsync` | What became of it? | translate the state of the tool into one of the four states below |

| State | Meaning |
|---|---|
| `Pending` | no server has taken it yet |
| `Accepted` | a server has taken it; says nothing about arrival |
| `Confirmed` | the recipient has confirmed it |
| `Failed` | the tool has given up |

The channel does **not** deal with deadlines, repeated checks, the order of channels or the output. That is done by `DeliveryPipeline`.

## Example: a shared folder

This channel puts the message as a file into a folder that both sides can reach, for example a network share or a USB drive. It is small enough to show everything that matters.

**Step 1.** `EmergencyKit/DropFolder/DropFolderChannel.cs`

```csharp
using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.DropFolder;

/// <summary>
/// Puts the message as a text file into a folder both sides can reach, e.g. a network share or a USB drive.
/// The recipient confirms it by creating a file with the same name and the extension <c>.read</c>.
/// The files are not encrypted.
/// </summary>
public sealed class DropFolderChannel(string folder) : IMessagingChannel
{
    public string Id => "drop-folder";

    public string DisplayName => "Drop folder";

    public Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken)
    {
        var exists = Directory.Exists(folder);
        return Task.FromResult(new Assessment(
            Id,
            DisplayName,
            exists ? Viability.Likely : Viability.Unlikely,
            [$"Folder {folder}: {(exists ? "found" : "not found")}"]));
    }

    public async Task<SendAttempt> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var path = Path.Combine(folder, $"{message.Id:N}.txt");
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, $"To: {message.Recipient}\n\n{message.Text}\n", cancellationToken).ConfigureAwait(false);
        File.Move(temporary, path); // The recipient never sees a half-written message.
        return new SendAttempt(Id, path);
    }

    public Task<ChannelDeliveryState> GetStateAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ChannelDeliveryStatus status =
            File.Exists(Path.ChangeExtension(attempt.Reference, ".read")) ? ChannelDeliveryStatus.Confirmed
            : File.Exists(attempt.Reference) ? ChannelDeliveryStatus.Accepted
            : ChannelDeliveryStatus.Failed;
        return Task.FromResult(new ChannelDeliveryState(
            status, status == ChannelDeliveryStatus.Failed ? "The message file is gone." : null));
    }
}
```

**Step 2.** Add an option in `Cli/KitOptions.cs`:

```csharp
public static readonly Option<DirectoryInfo?> DropFolderPath = new("--drop-folder") { Description = "Shared folder for the drop folder channel. Without it the channel is off." };
```

Add `DropFolderPath` to the option list in `Cli/CheckCommand.cs` and `Cli/SendCommand.cs`, next to `ReferenceName`.

**Step 3.** Register the channel in `Cli/KitComposition.cs`. This is the only place that knows all channels:

```csharp
// at the top
using EmergencyKit.DropFolder;

// in ComposeAsync: pass the option on
var (channels, lab) = BuildChannels(rpc, events, parse.GetValue(Account), labReceiver, catalog, tcp, timeout, samples, parse.GetValue(DropFolderPath));

// in BuildChannels: new last parameter "DirectoryInfo? dropFolder", and after the line that creates the list
if (dropFolder is not null)
{
    channels.Add(new DropFolderChannel(dropFolder.FullName));
}
```

**Step 4.** Test it: `EmergencyKit.Tests/DropFolder/DropFolderChannelTests.cs`

```csharp
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.DropFolder;

namespace EmergencyKit.Tests.DropFolder;

public sealed class DropFolderChannelTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task MissingFolderIsUnlikely()
    {
        var channel = new DropFolderChannel(Path.Combine(_folder, "missing"));

        Assessment assessment = await channel.AssessAsync(
            NetworkSnapshot.From(DateTimeOffset.UnixEpoch, []), CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
    }

    [Fact]
    public async Task IsAcceptedAfterSendingAndConfirmedByTheReadFile()
    {
        var channel = new DropFolderChannel(_folder);
        SendAttempt attempt = await channel.SendAsync(
            new OutgoingMessage(Guid.NewGuid(), "Bob", "Hello"), CancellationToken.None);

        ChannelDeliveryState sent = await channel.GetStateAsync(attempt, CancellationToken.None);
        await File.WriteAllTextAsync(Path.ChangeExtension(attempt.Reference, ".read"), "");
        ChannelDeliveryState read = await channel.GetStateAsync(attempt, CancellationToken.None);

        Assert.Equal(ChannelDeliveryStatus.Accepted, sent.Status);
        Assert.Equal(ChannelDeliveryStatus.Confirmed, read.Status);
    }
}
```

**Step 5.** Try it. [Usage](usage.md#build-and-define-short-commands) shows how to define `kit`. While `send` is waiting, create the empty file `<ID>.read` in the folder:

```powershell
kit send --account 5 --to "Bob" --text "All fine" --drop-folder C:\Shared
```

Real output of this example, with a Delta Chat account that was not set up:

```text
· Delta Chat: Unlikely
· Drop folder: Likely
...
· Trying Drop folder …
· Drop folder: Confirmed
...
Message 7047fe9d-ba25-489a-b258-79b4606e9d47
  Drop folder: confirmed (accepted after 0.00 s, confirmed after 6.01 s)

Result: delivered and confirmed by the recipient.
```

The kit skipped Delta Chat and used the next channel. Nothing in `DeliveryPipeline` had to be changed.

## Rules for a good channel

- **Rate honestly.** `Likely` only if everything that can be checked was checked. If something stays open, `Possible`. `Unlikely` only if something is measurably missing, because then the channel is not tried.
- **Give reasons.** Every rating carries lines the user can understand.
- **Check the way the tool connects.** Same server, same port, same proxy. Otherwise the rating describes a different path.
- **Never report `Accepted` as `Confirmed`.** Only something that really comes from the recipient counts as confirmation.
- **Throw an exception in `SendAsync` if nothing was sent.** The pipeline then tries the next channel. A failure in `AssessAsync` counts as `Unlikely`.
- **Do not catch cancellation.** Pass the `CancellationToken` on, so Ctrl+C works.
- **Use `message.Id`** if the tool has room for it. It lets you recognize duplicates.
- **If the ID is already in `channels.json`, remove the entry there.** The same ID twice stops the program.

**One known gap for a second channel:** `--to` is passed unchanged to every channel. A Delta Chat contact and a Matrix ID look different, so a real second channel needs an address book that maps one person to an address per channel. A good place is a small class that `KitComposition` hands to the channels.

**Another one:** `kit check` and `kit send` require `--account` and start the Delta Chat server. If it cannot be started, the program ends before other channels get their turn. A channel that should also work without Delta Chat needs this start to become optional, in `CheckCommand`, `SendCommand` and `KitComposition`.

---

# 3. Add a measurement

A measurement implements `INetworkCheck` and returns facts. It runs once, before the channels are rated.

The fact `tor` exists, but nothing measures it. This class does:

`EmergencyKit/Analysis/TorCheck.cs`

```csharp
using System.Net;

namespace EmergencyKit.Analysis;

/// <summary>Measures <see cref="Facts.Tor"/>: is a local Tor service listening on its SOCKS port?</summary>
public sealed class TorCheck(ITcpReachability tcp) : INetworkCheck
{
    private static readonly DnsEndPoint s_socksPort = new("127.0.0.1", 9050);

    public async Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken)
    {
        TcpResult result = await tcp.ConnectAsync(s_socksPort, cancellationToken).ConfigureAwait(false);

        // No local service is not proof that Tor is blocked: other apps bring their own Tor. So: Unknown, not No.
        return [new Fact(Facts.Tor, result.Connected ? FactState.Yes : FactState.Unknown, result.Describe(s_socksPort))];
    }
}
```

Register it in `KitComposition.ComposeAsync`:

```csharp
[new InternetCheck(...), new LocalNetworkCheck(), new TorCheck(tcp)]
```

`EmergencyKit.Tests/Analysis/TorCheckTests.cs`

```csharp
using EmergencyKit.Analysis;
using EmergencyKit.Tests.Fakes;

namespace EmergencyKit.Tests.Analysis;

public class TorCheckTests
{
    [Theory]
    [InlineData(true, FactState.Yes)]
    [InlineData(false, FactState.Unknown)]
    public async Task ReportsTheLocalService(bool listening, FactState expected)
    {
        IReadOnlyList<Fact> facts = await new TorCheck(new FakeTcp(_ => listening)).RunAsync(CancellationToken.None);

        Fact fact = Assert.Single(facts);
        Assert.Equal(Facts.Tor, fact.Name);
        Assert.Equal(expected, fact.State);
    }
}
```

The Tor path of Briar in `channels.json` uses the new fact without any further change.

**A completely new fact** also needs a constant in `Analysis/Facts.cs` and must be added to `Facts.Known` there. After that, `channels.json` may use it.

**`No` or `Unknown`?** `No` rules a path out. Use it only if the measurement really proves that something is missing. In every other case, use `Unknown`.

If several checks report the same fact, one `Yes` is enough. A check that crashes does not stop the program; it appears as `check-error` in the output.

---

# 4. Check other mail servers

Permanently: add them to `Servers` in `EmailPinger/EmailPinger.Cli/appsettings.json`. For a single run: `--config`, see [Usage](usage.md#6-examine-a-mail-server).

| Field | Values |
|---|---|
| `Country` | two letters |
| `Provider` | any name |
| `Host`, `Port` | the server |
| `Protocol` | `Smtp`, `Imap`, `Pop3` |
| `Tls` | `None`, `Implicit`, `StartTls` |

`MxDomains` lists domains for `--mx`, with `Country`, `Provider` and `Domain`. `EmailPinger.IntegrationTests` checks the servers over the real network.

---

# 5. Add a diagnosis

`EmailPinger/EmailPinger.Core/Analysis/Diagnosis.cs` turns measurements into explanations. There are two places:

| Kind of observation | Place | Example |
|---|---|---|
| visible in a single measurement | a new case in `Explain` | certificate rejected |
| only visible by comparing several | a new block in `Rank` with `Add(...)` | slower than the comparison path |

A case consists of a pattern and four values:

```csharp
{ SmtpStatusCode: 421 } =>
    ("Server temporarily unavailable", "The peer answered with SMTP status 421.",
     "Maintenance, overload or a limit on connections.", 6),
```

| Value | Rule |
|---|---|
| cause | short and neutral |
| evidence | what was measured, not what is suspected |
| alternative | always name harmless reasons too |
| rank | 6 for a clear answer from the other side, 4 for silence, 1 for unclear. Not a probability |

**The order matters:** the first matching case wins. The example must be above the general case for SMTP codes 400 to 599.

If the information does not exist yet, add it to `ProbeResult` and fill it in `MailKitServerProbe`. Add a test to `DiagnosisTests.cs`. It needs no network, you create the measurements yourself.

A new step of a connection additionally belongs in `ProbeStage` and in `FailureClassification.Classify`.

---

# 6. Add a measurement scenario

Add an entry to `scenarios` in `examples/lab-series.json` or in a copy:

```json
{ "label": "slow-send", "rules": [ "a-send-slow" ], "proxy": "socks5://127.0.0.1:25300" }
```

The names in `rules` must exist in the state file of MailNetworkLab, here `examples/deltachat-mailserver.json`. Several rules can be combined. Leave `control` switched on: without a control run you cannot tell whether the rule or something else caused the result.

New kinds of faults belong in MailNetworkLab. See its `docs/design.md`.

---

# 7. Add a command

1. Create a class in `EmergencyKit/Cli/` with a method `Create()` that returns a `Command`. `CheckCommand` is the shortest model.
2. Run the work inside `CommandGuard.RunAsync`. Expected errors then become a readable message and exit code 3.
3. Take shared options from `KitOptions`.
4. Add the command to the list in `Program.cs`.

---

# 8. Tests

| Replacement | Stands for | Use it to |
|---|---|---|
| `ScriptedChannel` | a channel that can send | play through a sequence of states |
| `GuidanceOnly` | a tool that is only suggested | check suggestions |
| `ScriptedRpc` | the Delta Chat server | answer calls without a real server |
| `FakeProbe`, `FakeTcp` | the network | define what is reachable |
| `FixedCheck` | a measurement | set facts |
| `ManualTime` | the clock | let 60 seconds pass immediately |
| `ScriptedMailServer`, `FakeSocks5Proxy` (EmailPinger) | real servers on your own computer | test real connections offline |

They are in the `Fakes` folder of the test projects. A test must not need the internet, the only exception being `EmailPinger.IntegrationTests`.

# 9. Conventions

- Microsoft's C# conventions: `s_` for private static fields, `_` for private fields, `var` only if the type is obvious.
- Warnings count as errors.
- One type per file, the namespace matches the folder.
- Package versions and build settings are in the project files (`.csproj`).
- `ConfigureAwait(false)` in library code and a `CancellationToken` for everything that waits.
- Numbers in the output use `CultureInfo.InvariantCulture`, so results look the same on every computer.
- Update `CHANGELOG.md` if behavior changes.
