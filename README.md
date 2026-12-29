# EmergencyKit (Notfallkoffer)

Proof of concept on the topic "Emergency kit for resilient communication over disrupted connections: a proof of concept with Delta Chat".

EmergencyKit exchanges short text messages between trusted contacts when the usual ways are unreliable. It measures the network, rates which channel is most likely to work, and sends over it. If a channel fails, the next one is tried. This cannot guarantee delivery, it only improves the odds. So far only Delta Chat can send. Matrix, Briar and Meshtastic are rated and suggested. The program can run from a USB drive on Windows and Linux.

## Get started

You need the .NET 10 SDK and two or three repositories **next to each other**, with exactly these folder names:

| Folder | Purpose | Needed |
|---|---|---|
| `EmergencyKit` | this repository: measures, rates, sends and verifies delivery | yes |
| `EmailPinger` | checks mail servers and explains errors; also usable on its own | yes, the kit is built with it |
| `MailNetworkLab` | creates controlled faults for testing | only for the lab |

```powershell
git clone https://github.com/FutureNoName/EmergencyKit.git EmergencyKit
git clone https://github.com/FutureNoName/EmailPinger.git EmailPinger
git clone https://github.com/FutureNoName/MailNetworkLab.git MailNetworkLab      # only for the lab
cd EmergencyKit
dotnet build
```

If the folder `EmailPinger` is missing, the build stops with a message that says so.

To check and send, you also need the Delta Chat server (npm package `@deltachat/stdio-rpc-server`) and a folder with a Delta Chat account. Neither is part of a repository.

```powershell
$env:DC_ACCOUNTS_PATH = "<folder with your Delta Chat accounts>"
dotnet run --project EmergencyKit -- check --account 5 --server-folder "<folder that contains node_modules>"
```

`check` measures and rates, it sends nothing. `5` is an example account ID. The accounts folder contains private keys and must never be published. [Usage](docs/usage.md#2-set-it-up) explains every step.

## Documentation

| Document | Content |
|---|---|
| [Usage](docs/usage.md) | setup, sending, output, USB drive, lab, safety, all options |
| [Extending](docs/extending.md) | add tools, channels, measurements and tests, with a complete example |
| [Architecture](docs/architecture.md) | structure, reasons for the design, evaluation, limits |
| [Measurement series](docs/measurement-series.md) | result of a real measurement series |
| [Changelog](CHANGELOG.md) | what changed and when |

The rest of this page describes the details of rating, sending and the lab commands.

## Sending with fallback (`check`, `send`)

`send` first measures the network, then rates every channel, tries the channels that can send (currently only Delta Chat) best first, and checks whether the message arrived. If a channel fails, the next one is tried. Whatever was not used and could still work is printed as an option for the user. `check` only measures and rates.

```powershell
dotnet run --project EmergencyKit -- check --account 1
dotnet run --project EmergencyKit -- send --account 1 --to "Bob (B)" --text "All fine" --output kit.jsonl
```

### Repository layout

EmergencyKit uses EmailPinger's probe through a project reference. EmailPinger is a separate repository next to this one:

```text
EmailPinger/                separate repository
  EmailPinger.Core/EmailPinger.Core.csproj
EmergencyKit/               this repository
  EmergencyKit.slnx
  EmergencyKit/             application
    Cli/                    one class per command, composition root (KitComposition)
    Analysis/               measured facts about the network
    Channels/               contracts and the catalog of described tools
    Delivery/               rate, send, verify, next channel
    DeltaChat/              the implemented channel
    Lab/                    measurements with MailNetworkLab (Measurement/, Series/)
  EmergencyKit.Tests/
  docs/                     documentation
  examples/                 measurement plans
```

If EmailPinger is somewhere else, build the project instead of the solution: `dotnet build EmergencyKit -p:EmailPingerRoot=<path to EmailPinger>/`. The slash at the end is necessary.

### Terms

| Term | Meaning |
| --- | --- |
| Fact | One measured statement: `internet`, `dns`, `local-network` are measured; `bluetooth`, `tor`, `lora-radio` are not measured and always "unknown" (never ruled out). |
| Rating | `Likely`: every check passed. `Possible`: nothing ruled it out, but not everything could be checked. `Unlikely`: a requirement is missing; the channel is neither tried nor suggested. |
| Messaging channel | Implements `IMessagingChannel` and can send. |
| Catalog channel | An entry in `channels.json`. It is rated and suggested, never used for sending. |

### How Delta Chat is rated

The kit reads the relays of the account (`list_transports`) and probes IMAP and SMTP with EmailPinger, using the same host, port, TLS mode and certificate policy as Delta Chat. SMTP and IMAP reachable on one relay: `Likely`. Only SMTP: `Possible`, because read receipts cannot arrive.

- Several samples: every server is probed `--probe-samples` times (default 2). If some samples fail and some succeed, the path counts as unstable and the rating is at most `Possible`.
- SOCKS5 proxy enabled: the relays are probed through the proxy, like Delta Chat connects. The proxy resolves host names, so there is no separate DNS step; a DNS failure behind the proxy shows up as `tcp_ip`.
- Other proxy kinds (HTTP, Shadowsocks): only the proxy itself is checked, so the rating is at most `Possible`.

Each server check is stored in the JSON output (`Assessments[].Checks`) with the failure class used by OONI ([Web Connectivity spec](https://github.com/ooni/spec/blob/master/nettests/ts-017-web-connectivity.md)):

| `Failure` | `Ooni` | Failed step |
| --- | --- | --- |
| `None` | `false` | none |
| `Dns` | `dns` | name resolution |
| `TcpIp` | `tcp_ip` | TCP connect (also: SOCKS5 proxy refused or could not reach the server) |
| `Tls` | `http-failure` | TLS handshake or, with implicit TLS, the first bytes |
| `MailProtocol` | `http-failure` | mail greeting or STARTTLS; OONI has no separate class for this, it counts as an application failure |

Times: the kit reads Delta Chat's event stream (`MsgDelivered`, `MsgRead`, `IncomingMsg`), so "accepted" and "confirmed" carry the time of the event, not of the next poll. The state itself still comes from `get_message`.

### When a message counts as delivered

| Outcome | Condition | Exit code |
| --- | --- | --- |
| confirmed | the recipient's read receipt arrived (state 28) | 0 |
| accepted, unconfirmed | the server accepted it (state 26), no receipt within `--confirm-timeout`. Partial success: no further channel is tried, because that would very likely create a duplicate. | 1 |
| not delivered | no channel had the message accepted within `--accept-timeout` | 2 |
| configuration or RPC error | e.g. contact not found, invalid catalog | 3 |

`check` returns 0 if at least one channel is at least `Possible`, otherwise 2.

Read receipts only arrive if the recipient has them enabled and opens the chat. "Accepted, unconfirmed" therefore does not mean "lost".

Duplicates: after an accept timeout Delta Chat keeps the message queued and may still send it later (`MayStillBeSent` in the JSON output). If the user then sends it with another tool, it can arrive twice. Every message has a GUID (`MessageId`) so copies can be matched in the results.

Lab only: `--lab-receiver <account>` lets the receiving lab account find the message and mark it as read, so the read receipt is produced without a person. The message then carries the tag `[ek <guid>]`.

### Adding a tool

Describe only (no code): add an entry to `channels.json`. `requires` may only use the facts above plus `endpoint` (one of the entry's own `endpoints` accepts TCP). The catalog is validated at start; unknown facts, duplicate IDs or upper-case IDs are rejected.

```json
{ "id": "signal", "displayName": "Signal", "summary": "…",
  "paths": [ { "name": "Internet", "requires": [ "internet", "endpoint" ] } ],
  "endpoints": [ "chat.signal.org:443" ] }
```

Implement (e.g. Matrix): write a class implementing `IMessagingChannel` (`AssessAsync`, `SendAsync`, `GetStateAsync`) and add it in `KitComposition.BuildChannels`. Remove its catalog entry, otherwise the ID is reported as duplicate. The pipeline polls `GetStateAsync` and applies the deadlines; the channel only maps its own states to `Pending`, `Accepted`, `Confirmed` or `Failed`. A new measured fact is an `INetworkCheck` plus a name in `Facts`.

## Testing Delta Chat delivery with MailNetworkLab

Two lab commands measure how Delta Chat behaves when the network between two contacts is disrupted. Setup of the local mail servers and the rules is described in MailNetworkLab's README ("Delta Chat with local mail servers").

```powershell
# Use a separate accounts folder for the lab, e.g. $env:DC_ACCOUNTS_PATH = "<folder>\lab-accounts"
dotnet run --project EmergencyKit -- lab-setup
# -> Sender alice@ru.lab: account 1; recipient bob@fr.lab: account 2; connected after 2.0 s.
dotnet run --project EmergencyKit -- lab-test --sender 1 --receiver 2 --to "Bob (B)" --label clean --output results.jsonl
# Toggle a rule in MailNetworkLab's control console, then measure again:
dotnet run --project EmergencyKit -- lab-test --sender 1 --receiver 2 --to "Bob (B)" --label relay-ab-cut --timeout 200
# Disrupt Bob's side too (MailNetworkLab proxy --listen-b 127.0.0.1:25301):
dotnet run --project EmergencyKit -- lab-test --sender 1 --receiver 2 --to "Bob (B)" --label b-receive-cut --receiver-proxy socks5://127.0.0.1:25301
```

`lab-setup` creates `alice@ru.lab` and `bob@fr.lab` on the lab servers and connects them with a SecureJoin invite, so both have each other as an encrypted contact. It accepts the lab's self-signed certificate and therefore only allows a loopback `--host`.

`lab-test` sets the sender's proxy (`proxy_url`, `proxy_enabled`), restarts IO, waits up to `--connect-wait` seconds for a connection, sends a tagged message, and polls message state, connectivity and the receiver every `--poll-ms` milliseconds. Previous proxy settings are restored afterwards unless `--keep-proxy` is given. `--no-proxy` measures without the proxy.

| Result | Meaning | Exit code |
| --- | --- | --- |
| delivered / accepted by server | state 26 or 28; with `--receiver` also arrived | 0 |
| failed | state 24, with Delta Chat's error text | 1 |
| timeout | end state not reached within `--timeout` | 2 |
| configuration or RPC error | e.g. contact not found | 3 |

Notes:

- Delta Chat usually retries instead of failing, so "timeout" is the expected result during a block. The message stays queued and is sent later. Measured: about 30 s between attempts, so allow `--timeout 150` or more for recovery tests.
- "Accepted by server" means the sender's provider took the message. A server-to-server disruption shows as accepted at once but late arrival, which only `--receiver` measures.
- Times come from polling and are accurate to about `--poll-ms`.
- `--to` accepts display name, name, address or contact ID. Contacts without a key are not always listed; use the address or ID then.
- Choose the Delta Chat server with `--server-folder <folder>`: either the folder that contains `deltachat-rpc-server` or the one that contains its `node_modules`. Alternatives are `--server <file>` and the environment variable `DELTACHAT_RPC_SERVER`. Every command accepts these options. Without any of them the system searches its `PATH`.
- The RPC server and Delta Chat Desktop must not use the same accounts folder at the same time.

Started without a command, the program prints its help. `smoke-test --account <id> --to <contact>` sends one real message with a fixed text.

## Measurement series (`lab-series`)

Lab only. Sends the same kind of message again and again while MailNetworkLab rules are switched on and off, and writes one JSON line per run plus a Markdown summary. Needs a running MailNetworkLab proxy (see MailNetworkLab's README) and the two lab accounts.

```powershell
dotnet run --project EmergencyKit -- lab-series --account 1 --to "Bob (B)" --lab-receiver 2 `
  --plan examples/lab-series.json `
  --lab-control ..\MailNetworkLab\MailNetworkLab\bin\Release\net10.0\MailNetworkLab.dll `
  --state ..\MailNetworkLab\run\ms-state.json --results series.jsonl
```

Per repetition and scenario (before every run the sender's IO is restarted, so each run starts with fresh connections):

1. Control run: same proxy, no rule active (skipped for scenarios without rules, and with `"control": false`).
2. Measured run: the scenario's rules on, normal `send`, rules off.
3. Follow-up: up to `drainTimeout` seconds the message is followed until it arrived and was confirmed. Times count from switching the rules off (recovery time) and are only recorded for steps that had not happened during the run. The number of copies at the receiver shows duplicates.

All rules of the plan are switched off at the start and at the end (also after an error or Ctrl+C), and the sender's previous proxy settings are restored. Why the restart: switching a rule resets open sessions in MailNetworkLab, including Delta Chat's idle SMTP connection. In the lab the next send then waited 30 s before reconnecting (also after `maybe_network`), so without the restart one run's disturbance delayed the next control run. The same 30 s is part of the measured runs, since the rule change resets the connection there too. Control and measured run of a repetition always run in this order, so a slow change over time (e.g. a filling queue) affects the measured runs more; repeat the series to see it.

Plan (`examples/lab-series.json`, comments allowed; times in seconds):

| Field | Meaning |
| --- | --- |
| `repetitions` | repetitions of the whole scenario list |
| `scenarios[]` | `label`, `rules` (MailNetworkLab rule ids, may be empty), optional `proxy` for the sender during the scenario |
| `acceptTimeout`, `confirmTimeout`, `pollMs` | as in `send` |
| `drainTimeout` | follow-up time after the rules are lifted; 0 = no follow-up |
| `pause` | wait between runs |
| `control` | control runs on/off (default on) |

The summary (`--summary`, default: results file with `.md`) contains:

- Delivery per scenario and run kind: counts per outcome, median [min–max] of accepted, arrived and confirmed time, arrivals and confirmations that only happened after the rules were lifted, with their recovery time, duplicates.
- Prediction vs. result: Delta Chat's rating against the outcome over all runs (a confusion matrix).
- Comparison with the control in OONI's scheme ([interpreting OONI data](https://ooni.org/support/interpreting-ooni-data/)): `blocking` is the failure class that occurred only in the measured run; failing in both runs is no sign of blocking; an unstable or missing control gives "unclear". `accessible` = all samples of the measured run succeeded.
- Validity: control runs that were not confirmed. For those repetitions the measured result cannot be put down to the rule.

Limits:

- The lab relays are addressed by IP (127.0.0.1), and through SOCKS5 the proxy resolves names. DNS tampering can therefore not be shown on this path; MailNetworkLab's `compare` fixtures cover it for EmailPinger.
- A `blackhole` rule on the proxy still answers the SOCKS5 connect, so it appears as `http-failure` (silence after connect), not as `tcp_ip`. Use `synDrop`/`synReject` for TCP-level blocking.
- The comparison only uses the kit's own pre-checks. If the pipeline rates Delta Chat `Unlikely`, nothing is sent, and there is no delivery time for that run.
