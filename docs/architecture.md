# Architecture

1. [The problem and the idea](#1-the-problem-and-the-idea)
2. [Overview](#2-overview)
3. [What happens during `kit send`](#3-what-happens-during-kit-send)
4. [EmailPinger](#4-emailpinger)
5. [EmergencyKit](#5-emergencykit)
6. [MailNetworkLab](#6-mailnetworklab)
7. [Design decisions and their reasons](#7-design-decisions-and-their-reasons)
8. [Connection to research](#8-connection-to-research)
9. [How it was evaluated](#9-how-it-was-evaluated)
10. [Limits](#10-limits)
11. [Next steps](#11-next-steps)

---

# 1. The problem and the idea

When a connection is disrupted, a messenger usually shows only "connecting" or a clock symbol. The user does not learn whether waiting helps, whether another server would work or whether a completely different tool is needed.

The kit answers these questions with measurements. From this follow the requirements that shape the structure:

| Requirement | Consequence for the structure |
|---|---|
| decide before sending, not after a long wait | measuring and rating are separate steps before sending |
| the user must be able to follow the decision | every fact and every rating carries its reasons |
| tools come and go | channels are interchangeable behind one interface |
| usable by people without programming knowledge | tools can be described in a text file |
| it must be possible to check whether the rating is right | a lab with controlled faults and a control path |
| it must not claim too much | "unknown" is a separate state, no percentages, no blame |

---

# 2. Overview

```mermaid
flowchart LR
    subgraph EmergencyKit
        CLI[Cli] --> P[Delivery<br>DeliveryPipeline]
        P --> A[Analysis<br>facts]
        P --> C[Channels<br>interfaces, catalog]
        C --- D[DeltaChat<br>DeltaChatChannel]
    end
    D --> E[EmailPinger.Core<br>Probing, Analysis]
    D <-->|JSON-RPC| R[deltachat-rpc-server]
    E --> M[(Mail servers)]
    R --> M
    L[MailNetworkLab<br>faults] -.->|only for tests| M
```

| Program | Question it answers | Knows about |
|---|---|---|
| **EmailPinger** | Where does the connection to a mail server fail? | nothing else |
| **EmergencyKit** | Which way is most promising, and did the message get through? | EmailPinger.Core |
| **MailNetworkLab** | How do both behave during a known fault? | nothing else |

**Why three programs?**

- The measuring program must not know which fault is switched on. Otherwise it could confirm itself. Separate programs make that impossible by design.
- EmailPinger is useful on its own, for example to compare providers.
- The lab does not belong on an emergency USB drive.

**Three repositories:** each program has its own. EmailPinger and MailNetworkLab work without the others. EmergencyKit needs `EmailPinger.Core` as source code in the folder next to it.

| Way to connect them | Assessment |
|---|---|
| **Clone next to each other** (chosen) | one `git clone` more, no tools, changes to both can be tried immediately. Nothing records which versions fit together, so update both at the same time |
| Git submodule | records the exact version, but is easy to get wrong in everyday use |
| NuGet package | clean version numbers, but every change to the library needs a published package first |

If the kit is ever released in versions, a submodule or a package is worth another look.

**Dependencies only go in one direction:** EmergencyKit uses `EmailPinger.Core` as a library. EmailPinger knows nothing about EmergencyKit. The lab is not referenced by either. EmergencyKit only calls it as a separate program, and only in `lab-series`, to switch rules.

---

# 3. What happens during `kit send`

```mermaid
sequenceDiagram
    participant U as User
    participant P as DeliveryPipeline
    participant N as NetworkAnalyzer
    participant C as Channels
    participant S as Delta Chat server
    U->>P: send(message)
    P->>N: measure
    N-->>P: facts (yes / no / unknown)
    P->>C: rate against the facts
    C-->>P: rating + reasons
    loop best channel first, at least "possible"
        P->>C: SendAsync
        C->>S: hand over the message
        loop every 0.5 s until a deadline
            P->>C: GetStateAsync
            C-->>P: pending / accepted / confirmed / failed
        end
    end
    P-->>U: result, attempts, suggestions
```

The decision after each attempt:

| State when the attempt ends | Next step | Why |
|---|---|---|
| confirmed | stop, success | the recipient has it |
| accepted, but no confirmation in time | stop, partial success | it is probably on its way; a second channel would very likely create a duplicate |
| not accepted in time | next channel | no server has it. It may still go out later, so the record is marked `MayStillBeSent` |
| failed or not sendable | next channel | |
| no channel left | list suggestions | the user can continue by hand |

The two deadlines are separate because they mean different things. The first asks whether **your own side** works. The second asks whether **the other side** has read the message, which can take as long as a person needs.

---

# 4. EmailPinger

```text
EmailPinger.Core
  Configuration   which servers, which deadlines; checked at the start
  MxLookup        which server receives mail for a domain
  Probing         one measurement → ProbeResult
  Analysis        measurements → explanation
EmailPinger.Cli   commands and output
```

**One measurement** goes through these steps and notes the last one it reached:

```text
Dns → Tcp → Tls → mail greeting (or STARTTLS) → Close → Complete
```

This one piece of information carries the whole interpretation. If TCP works and TLS does not, the address is not blocked, but something intervenes afterwards.

**Measuring and interpreting are separate.** `Probing` only delivers facts, `Analysis` only works with them and never opens a connection. This has two advantages: the interpretation can be tested with made-up measurements, and stored measurements could be interpreted again later with better rules.

**Two kinds of interpretation:**

| Class | Result | For |
|---|---|---|
| `Diagnosis` | ordered list of explanations, each with evidence and a harmless alternative | people |
| `FailureClassification` | one of `dns`, `tcp_ip`, `http-failure`, `false` | programs and comparison with other studies |

**Details that matter for correct measurements:**

- The socket connects to exactly the addresses that the DNS query returned. A second, hidden query could give a different answer.
- DNS and every connection attempt have their own deadlines, so a slow resolver does not use up the time of the connection.
- `analyze` does not retry. A retry would hide exactly the instability it is looking for.
- Target and control are measured alternately, so a slow program start or a change in the network affects both.
- Certificates are checked strictly. A foreign certificate is a finding, not something to click away.

---

# 5. EmergencyKit

```text
Cli/         one class per command, output, KitComposition
Analysis/    measures facts
Channels/    interfaces, ratings, catalog
Delivery/    the sequence and its result
DeltaChat/   the only channel that can send so far
Lab/         measurements with controlled faults
```

## Facts

`NetworkAnalyzer` runs all `INetworkCheck` classes and merges their facts into a `NetworkSnapshot`. A fact has three states. **Unknown is not the same as No:** in an emergency, hiding a way that works is worse than naming an uncertain one. A fact that nobody measured is therefore `Unknown` and never rules anything out.

The internet check connects to IP addresses, not to names. With names, a mere DNS failure would look like "no internet".

## Channels

```mermaid
classDiagram
    class ICommunicationChannel {
        Id
        DisplayName
        AssessAsync(snapshot) Assessment
    }
    class IMessagingChannel {
        SendAsync(message) SendAttempt
        GetStateAsync(attempt) ChannelDeliveryState
    }
    class IGuidanceSource {
        Guidance
    }
    ICommunicationChannel <|-- IMessagingChannel
    IMessagingChannel <|.. DeltaChatChannel
    IMessagingChannel <|.. LabReadReceiptChannel
    ICommunicationChannel <|.. GuidanceChannel
    IGuidanceSource <|.. GuidanceChannel
```

The interfaces are split because there are two kinds of tools: those the program can operate and those it can only recommend. Both can be rated. Only the first kind can send. This way the compiler prevents the pipeline from trying to send over a tool that is only described.

`LabReadReceiptChannel` wraps another channel and plays the recipient. The pipeline does not notice the difference, so the lab measures exactly the code that is also used in everyday life.

## Delta Chat

`DeltaChatChannel` rates with the real settings of the account: it asks Delta Chat for the mail servers in use and measures them with EmailPinger, with the same host, port, encryption and certificate policy and through the same SOCKS5 proxy.

| Sending (SMTP) | Receiving (IMAP) | Rating | Reason |
|---|---|---|---|
| works | works | likely | |
| works, sometimes fails | works, sometimes fails | possible | Delta Chat retries, but it can take time |
| works | fails | possible | the message goes out, but the receipt cannot come back |
| fails | any | unlikely | |

With several mail servers, one complete server is enough. If one of the complete servers is unstable, the rating is `possible` even if another one is stable; this is deliberately cautious.

**Connection to Delta Chat.** The server runs as a separate process. Requests and answers are lines of JSON over its standard input and output. A background task assigns every answer to its request, so several can run at the same time. This is necessary because the query for events waits until something happens.

**State and time come from two sources.** The state of a message is asked with `get_message` and is binding. The event stream only adds the exact time. If the stream fails, the kit still works, just with less exact times.

## Composition

`KitComposition` is the only place that creates and connects the parts. All other classes receive what they need in their constructor and only know interfaces. That is why the tests run without a network, without Delta Chat and without real waiting times.

---

# 6. MailNetworkLab

The lab is a separate project. In short:

- It simulates mail, DNS and web servers on `127.0.0.1`, or it stands as a proxy between Delta Chat and a mail server.
- Every fault is a rule in a file. Rules can be switched while it is running.
- For every disturbed path there is an undisturbed control path.
- It writes a journal of what really happened. A rule that is switched on is no proof that it took effect.

Because the pinger does not read this journal, you can compare afterwards: what was really disturbed, and what did the program detect?

---

# 7. Design decisions and their reasons

| Decision | Reason | Price |
|---|---|---|
| **Measure before sending** | Delta Chat keeps trying silently. The user would only notice after minutes that nothing works | a few seconds at the start; the situation can change between measuring and sending |
| **Delta Chat as the first channel** | works with any mail server, so there is no central service to block; encrypted; can be controlled by programs; can use several servers and proxies | depends on mail servers being reachable; visible as mail traffic |
| **Three levels, no percentages** | there is no data from which a probability could be calculated. A number would look more exact than it is | coarse |
| **Reasons for every rating** | the user can judge for themselves and recognize errors | longer output |
| **Channels one after another** | no duplicates, clean times per channel | slower than sending over all at once |
| **Stop at "accepted"** | duplicates confuse and can look like spam | uncertainty remains until the receipt arrives |
| **Read receipt as the only confirmation** | a server can accept a message and discard it. Only the recipient can prove arrival | the recipient must have receipts switched on |
| **Catalog in a JSON file** | new tools without programming, can be adapted on the USB drive | can only express simple requirements |
| **Strict check of the catalog** | a typing error would otherwise silently lead to a wrong recommendation | the program does not start with an invalid file |
| **OONI's failure classes** | known, documented and comparable with other measurements | TLS and mail errors share one class there; the kit also stores its own, finer class |
| **Several samples per server** | one failure can be chance; mixed results show an unstable line | more time and traffic |
| **Control run before every fault** | without it, nobody could tell whether the fault or something else was the reason | twice the number of runs |
| **Separate Delta Chat process** | uses the official, maintained core instead of a reimplementation | an additional file that has to be present |
| **Command line instead of a graphical interface** | small, runs from a USB drive, can be used in scripts and series | not suitable for every user |
| **.NET** | one code base for Windows and Linux, can be published without installation | about 80 MB per system |

---

# 8. Connection to research

The project is based on the survey by Wendzel, Volpert, Zillien, Lenz, Rünz and Caviglione: [*A survey of internet censorship and its measurement: Methodology, trends, and challenges*](https://doi.org/10.1016/j.cose.2025.104732), Computers & Security 164 (2026), 104732. It describes how networks are disrupted deliberately and how this can be measured. The section numbers refer to it.

| Survey | What it says | What became of it here |
|---|---|---|
| 4.2 | four basic actions: eliminate content, prevent access, limit communication, monitor | the kit deals with *prevent* and *limit*. It does not protect against monitoring |
| 5.1, 5.3 | blocking of addresses, dropping or resetting connections | failure class `tcp_ip`; lab rules such as `a-tcp-drop` and `a-tcp-reject` |
| 5.4 | manipulated or missing DNS answers | failure class `dns`; the fact `dns` is separate from `internet` |
| 5.6 | an undesired message can be reported as delivered but actually be deleted | "accepted" and "confirmed" are separate; lab rule `accept-discard` |
| 5.7 | intervention during TLS, for example based on the server name | separate TLS step; lab rules `tls-name` and `a-tls-reset` |
| 6.3 | measuring impaired connections by comparison | samples on target and control path |
| 6.9 | a timeout can be interference or an ordinary fault, so measurements are repeated | several samples, "possible causes" instead of a verdict |
| 6.9 | control measurements can themselves mislead | an unstable control gives "unclear" |
| 8 | OONI treats differences between measurement and control as anomalies | the same classes and the same comparison |

The survey is about measuring interference. The step from there to a decision, namely which channel to use next, is the contribution of this project.

The table names the lab rules from the files `portable.json` and `deltachat-mailserver.json` in the folder `examples` of MailNetworkLab. MailNetworkLab has its own, more detailed comparison in `docs/survey-coverage.md`.

---

# 9. How it was evaluated

**Automated tests:** 82 for EmergencyKit, 48 for EmailPinger. They check the logic with replaced networks and clocks. They do not show how good the ratings are in reality.

**Measurement series:** real Delta Chat, two test accounts, local mail servers, five scenarios, two repetitions, a control run before every fault, 18 runs in total. The full result is in [Measurement series](measurement-series.md).

| Rating | Runs | Result |
|---|---|---|
| likely | 10 | all confirmed |
| possible | 4 | 1 confirmed, 2 accepted, 1 not delivered |
| unlikely | 4 | not tried |

**What this shows:** in this setup, no message failed that was rated `likely`. The middle level really is a mixture. All control runs were delivered and confirmed, so the deviations come from the faults.

**What it does not show:**

- Two repetitions per scenario are too few for statistics.
- Nothing was sent for `unlikely`. Whether a message would have got through anyway is not known.
- Everything ran on one Linux computer. Real delays, real providers and real blocking were not part of it.

---

# 10. Limits

| Limit | Consequence |
|---|---|
| Only one channel can send | falling back to a second channel is built and tested, but has no effect in everyday use yet |
| `kit check` has no control path | it cannot tell a broken mail server from a blocked one. `pinger analyze` can |
| Snapshot in time | the situation can change right after the measurement |
| Bluetooth, Tor and LoRa are not measured | such paths are `possible` at best, unless another path of the tool is likely |
| A local network is enough for Briar | too optimistic if the contact is far away |
| The internet check uses fixed addresses | where they are blocked, `internet` is wrongly `no`. Can be changed with `--reference` |
| Only the user's own side is measured | a disruption at the recipient's end only shows as a missing confirmation |
| No throughput measurement | throttling is only noticed if a deadline passes |
| HTTP and Shadowsocks proxies | only the proxy itself is checked, not the mail server behind it |
| A complete shutdown | without any network, only the suggestions for local tools remain |
| Does not disguise itself | see [Safety](usage.md#8-safety) |
| Not tested on Windows yet | builds for Windows are created, but were not run |

---

# 11. Next steps

1. **A second channel that can send.** Only then does the automatic switching pay off. This needs an address book and a Delta Chat server that is optional, see [Extending](extending.md#rules-for-a-good-channel).
2. **Test on Windows.**
3. **More repetitions** and a series that also sends for `unlikely`, to find out how often this rating is wrong.
4. **A control path for `kit check`**, for example a mail server with another provider.
5. **Measure Tor.** A tested example is in [Extending](extending.md#3-add-a-measurement).
6. **Rate Briar more carefully**, by asking whether the contact is nearby.
