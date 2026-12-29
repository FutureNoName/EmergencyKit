# Usage

1. [What you need](#1-what-you-need)
2. [Set it up](#2-set-it-up)
3. [Check the situation](#3-check-the-situation)
4. [Send a message](#4-send-a-message)
5. [Run it from a USB drive](#5-run-it-from-a-usb-drive)
6. [Examine a mail server](#6-examine-a-mail-server)
7. [Create faults in the lab](#7-create-faults-in-the-lab)
8. [Safety](#8-safety)
9. [All commands and options](#9-all-commands-and-options)
10. [Troubleshooting](#10-troubleshooting)

The examples use PowerShell on Windows. Differences on Linux are mentioned where they matter. `5` stands for your account ID and `Bob` for your contact.

> The programs were built and tested on Linux. A complete test on Windows is still pending.

---

# 1. What you need

| Component | Needed for | Where it comes from |
|---|---|---|
| .NET 10 SDK (10.0.100 or later) | building | Microsoft |
| `EmergencyKit` | everything | this repository |
| `EmailPinger` | everything, because the kit is built with it | separate repository, cloned next to this one |
| `deltachat-rpc-server` | `check`, `send` and the lab commands | npm package `@deltachat/stdio-rpc-server` |
| A Delta Chat account | `check`, `send` | see [Accounts](#accounts) |
| `MailNetworkLab` | only the lab | separate repository, cloned next to the others |

`deltachat-rpc-server` is Delta Chat without a user interface. The kit starts it, talks to it and stops it again.

---

# 2. Set it up

## The repositories

```powershell
git clone https://github.com/FutureNoName/EmergencyKit.git EmergencyKit
git clone https://github.com/FutureNoName/EmailPinger.git EmailPinger
git clone https://github.com/FutureNoName/MailNetworkLab.git MailNetworkLab      # only for the lab
```

The three folders lie next to each other, and their names must be exactly these. To update, run `git pull` in each folder.

## The Delta Chat server

```powershell
mkdir C:\Tools; cd C:\Tools        # any folder
npm install @deltachat/stdio-rpc-server
```

The kit looks for the server in this order:

| Priority | Setting | Value |
|---|---|---|
| 1 | `--server <file>` | the server file itself |
| 1 | `--server-folder <folder>` | the folder with the server file, or the folder that contains `node_modules` |
| 2 | environment variable `DELTACHAT_RPC_SERVER` | the server file itself |
| 3 | none | the system searches its `PATH` |

`--server` and `--server-folder` cannot be combined. The examples below use the environment variable:

```powershell
$env:DELTACHAT_RPC_SERVER = "C:\Tools\node_modules\@deltachat\stdio-rpc-server-win32-x64\deltachat-rpc-server.exe"
```

## Accounts

Delta Chat keeps its accounts in a folder with the file `accounts.toml`. The environment variable `DC_ACCOUNTS_PATH` names this folder. Without it, the server uses the folder `accounts` in the current directory.

The kit does not create accounts for everyday use. It works with accounts that already exist, including their contacts and keys. Two ways to get there:

- **Use an existing accounts folder.** Close every other program that uses it first, for example Delta Chat Desktop.
- **Import a backup.** Export one in the Delta Chat app and import it through the server. The server speaks JSON-RPC, one request per line:

```powershell
$env:DC_ACCOUNTS_PATH = "<new folder>"
& $env:DELTACHAT_RPC_SERVER
# Type or paste these lines one after the other and wait for each answer:
{"jsonrpc":"2.0","id":1,"method":"add_account","params":[]}
{"jsonrpc":"2.0","id":2,"method":"import_backup","params":[1,"C:/path/to/backup.tar",null]}
# Ctrl+C ends the server.
```

`add_account` answers with the account ID. Use it as the first parameter of `import_backup`. The last parameter is the passphrase or `null`. These methods belong to Delta Chat, not to this project. Their names and parameters were checked against server version 2.73.0; the import itself was not tested here.

**Find the account ID:**

```powershell
$env:DC_ACCOUNTS_PATH = "<accounts folder>"
& $env:DELTACHAT_RPC_SERVER
# Paste this line and wait for the answer. Ctrl+C ends the server.
{"jsonrpc":"2.0","id":1,"method":"get_all_accounts","params":[]}
```

Every entry in the answer has an `id`. `"kind":"Unconfigured"` means that no email account is set up in it.

> The accounts folder contains private keys and messages. Never publish it or pass it on.

## Build and define short commands

The rest of this document uses the short commands `kit`, `pinger` and `lab`. Build once, starting in the folder that contains the repositories:

```powershell
cd EmergencyKit
dotnet build EmergencyKit -c Release
dotnet build ../EmailPinger/EmailPinger.Cli -c Release
dotnet build ../MailNetworkLab/MailNetworkLab -c Release      # only for the lab
```

Then paste this into every new window, in the same folder `EmergencyKit`:

```powershell
$repos = Split-Path $PWD.Path
function kit    { dotnet "$repos/EmergencyKit/EmergencyKit/bin/Release/net10.0/EmergencyKit.dll" @args }
function pinger { dotnet "$repos/EmailPinger/EmailPinger.Cli/bin/Release/net10.0/EmailPinger.dll" @args }
function lab    { dotnet "$repos/MailNetworkLab/MailNetworkLab/bin/Release/net10.0/MailNetworkLab.dll" @args }
$env:DELTACHAT_RPC_SERVER = "C:\Tools\node_modules\@deltachat\stdio-rpc-server-win32-x64\deltachat-rpc-server.exe"
$env:DC_ACCOUNTS_PATH = "<accounts folder>"
```

On Linux with bash:

```sh
repos=$(dirname "$PWD")
kit()    { dotnet "$repos/EmergencyKit/EmergencyKit/bin/Release/net10.0/EmergencyKit.dll" "$@"; }
pinger() { dotnet "$repos/EmailPinger/EmailPinger.Cli/bin/Release/net10.0/EmailPinger.dll" "$@"; }
lab()    { dotnet "$repos/MailNetworkLab/MailNetworkLab/bin/Release/net10.0/MailNetworkLab.dll" "$@"; }
export DELTACHAT_RPC_SERVER=/path/to/deltachat-rpc-server
export DC_ACCOUNTS_PATH=/path/to/accounts
```

Without short commands, `dotnet run --project EmergencyKit -- check --account 5` does the same as `kit check --account 5`.

---

# 3. Check the situation

```powershell
kit check --account 5
```

`check` measures and rates. It sends no message.

This is real output from a computer without DNS, with an account that has no mail server set up:

```text
Network
  dns: no – example.org: HostNotFound
  internet: yes – 1.1.1.1:443 reachable (7 ms); 9.9.9.9:443 reachable (1 ms)
  local-network: yes – Active interfaces: eth0

Channel ratings
  Delta Chat: unlikely
    - Account 1 has no relay configured.
  Delta Chat with another relay or proxy: likely
    - Path "Internet": internet=yes
  Matrix: unlikely
    - matrix.org:443 not reachable (HostNotFound)
    - Path "Homeserver over the internet": internet=yes, endpoint=no
  Briar: likely
    - Path "Tor": internet=yes, tor=not checked
    - Path "Same Wi-Fi": local-network=yes
    - Path "Bluetooth in range": bluetooth=not checked
  Meshtastic: possible
    - Path "LoRa radio": lora-radio=not checked
```

## The first block: facts

| Fact | How it is measured |
|---|---|
| `internet` | a TCP connection to `1.1.1.1:443` or `9.9.9.9:443` succeeds |
| `dns` | the system resolves `example.org` |
| `local-network` | a network interface other than loopback is up and has an address |

A fact is `yes`, `no` or `unknown`. If the reference addresses are blocked where you are, choose others:

```powershell
kit check --account 5 --reference 8.8.8.8:443 --reference-name wikipedia.org
```

## The second block: ratings

| Rating | Meaning | What `send` does |
|---|---|---|
| `likely` | every check passed | tries it first |
| `possible` | nothing speaks against it, but something could not be checked or is unstable | tries it after the likely ones |
| `unlikely` | something it needs is measurably missing | does not try it and does not suggest it |

The lines with `-` are the reasons. For Delta Chat they show every mail server of the account, how many samples got through and at which step the others failed.

| Failure class | It failed at | Typical reasons |
|---|---|---|
| `dns` | looking up the name | resolver down, name blocked, typing error |
| `tcp_ip` | establishing the connection | server down, firewall, address blocked |
| `http-failure` | TLS or the mail greeting | filtering by name, broken certificate, overloaded server |

The names come from [OONI](https://ooni.org), a project that measures network interference. `http-failure` also covers mail here, because OONI has no class of its own for it.

> A failure class says **where** it failed. The same class can have a harmless reason.

---

# 4. Send a message

```powershell
kit send --account 5 --to "Bob" --text "All fine here"
```

> This sends a real message. So does `kit smoke-test`.

`--to` accepts the display name, the name, the email address or the contact ID. The person must already be a contact of the account.

What happens:

1. Measure and rate, as in `check`.
2. Try the best channel that can send.
3. Every 0.5 seconds, check what became of the message.
4. Depending on the result, stop, try the next channel or list other options.

| Result | Meaning | Exit code | What you should do |
|---|---|---|---|
| delivered and confirmed | the recipient's read receipt arrived | 0 | nothing |
| partial success | the mail server took the message, no receipt within the deadline | 1 | wait; the recipient may simply not have opened it |
| not delivered | no server took the message | 2 | look at the suggestions |
| error | wrong contact, wrong option, server missing | 3 | read the message on the screen |

Read receipts only arrive if the recipient has them switched on and opens the chat.

**Avoid duplicates.** If Delta Chat could not hand over a message in time, it keeps the message in its queue and may send it later. The output says so. If you send the text again with another tool, it can arrive twice.

## Tune the deadlines

| Situation | Setting |
|---|---|
| slow or unstable line | `--accept-timeout 150`. Delta Chat waits about 30 seconds between two attempts |
| do not wait for the receipt | `--confirm-timeout 0` |
| server checks run into the deadline | `--probe-timeout 15` |
| tell an unstable line from a blocked one | `--probe-samples 5` |

## Collect results

`--output results.jsonl` appends one line of JSON per run. It contains the facts, all ratings with their checks, every attempt with its times and the suggestions. An example of how to read it:

```powershell
Get-Content results.jsonl | ConvertFrom-Json | Select-Object Outcome, MessageId
```

Only `send` writes these two fields. `check` writes `snapshot` and `assessments`.

---

# 5. Run it from a USB drive

Publish once on a computer with the .NET SDK. The result needs no installation on the other computer:

```powershell
cd EmergencyKit
dotnet publish EmergencyKit -c Release -r win-x64   --self-contained -o <drive>\kit-win
dotnet publish EmergencyKit -c Release -r linux-x64 --self-contained -o <drive>\kit-linux
```

Each folder takes up about 80 MB. Suggested layout:

```text
<drive>\
  kit-win\EmergencyKit.exe       with channels.json next to it
  kit-linux\EmergencyKit
  server\node_modules\...        npm package of the Delta Chat server
  accounts\                      private!
```

Drive letters change, so use paths relative to the folder you are in:

```powershell
cd <drive>\
$env:DC_ACCOUNTS_PATH = "$PWD\accounts"
.\kit-win\EmergencyKit.exe check --account 5 --server-folder .\server
```

`npm install` only downloads the server for the system it runs on. For Windows and Linux on one drive, name both and add `--force`, because npm otherwise refuses the package of the other system:

```powershell
npm install --force @deltachat/stdio-rpc-server @deltachat/stdio-rpc-server-win32-x64 @deltachat/stdio-rpc-server-linux-x64
```

> Everyone who has the drive has your account. Encrypt the drive, for example with VeraCrypt or BitLocker To Go.

---

# 6. Examine a mail server

`pinger` checks mail servers without logging in and without sending anything. It comes from the repository EmailPinger and also works without the kit.

**Many servers at once:**

```powershell
pinger                        # all 16 included servers in France and Russia
pinger -c RU --mx             # Russia only, plus the servers that receive mail
pinger -c FR -v               # with greeting, TLS details and log
```

**Your own servers.** Write a file and choose a country code that is not in the included list:

```json
{
  "EmailPinger": {
    "Servers": [
      { "Country": "XX", "Provider": "My provider", "Host": "smtp.example.org", "Port": 465, "Protocol": "Smtp", "Tls": "Implicit" },
      { "Country": "XX", "Provider": "My provider", "Host": "imap.example.org", "Port": 993, "Protocol": "Imap", "Tls": "Implicit" }
    ]
  }
}
```

```powershell
pinger --config my-servers.json -c XX
```

The `-c XX` is necessary. The file is laid over the included list entry by entry: your first server replaces the first included one, and the rest of the included list stays.

**One server in detail:**

```powershell
pinger analyze --host smtp.example.org --port 465 --tls Implicit
```

`analyze` measures several times and lists possible explanations, the most specific first. The order is not a probability.

**With a comparison.** A second path that is known to work makes the result much more meaningful, for example the same server through another DNS resolver:

```powershell
pinger analyze --host smtp.example.org --port 465 --tls Implicit --control-dns 9.9.9.9:53
```

| Target | Comparison | Meaning |
|---|---|---|
| fails | works | something on the target path is different: worth examining |
| fails | fails | the server or your connection is the problem, no sign of blocking |
| works | works | no anomaly in this moment |
| any | sometimes works | no reliable statement, measure again |

---

# 7. Create faults in the lab

The lab creates faults on purpose, on your own computer and without touching other people's servers. It needs the repository MailNetworkLab. All commands start in the folder `EmergencyKit` and use the [short commands](#build-and-define-short-commands).

| Setup | What is real | Runs on | Commands |
|---|---|---|---|
| Simulated servers | EmailPinger | Windows, Linux | `lab serve`, `lab control` |
| Fault proxy | EmergencyKit, Delta Chat and your mail server | Windows, Linux | `lab proxy`, `lab control` |
| Local mail servers | everything, but with test accounts | Linux, WSL2 | `lab-setup`, `lab-test`, `lab-series` |

Every fault is a rule in a state file. `lab control` switches rules while the lab is running. Always work with a copy of the example file:

```powershell
mkdir ../MailNetworkLab/run
cp ../MailNetworkLab/examples/portable.json ../MailNetworkLab/run/state.json
cp ../MailNetworkLab/examples/deltachat.json ../MailNetworkLab/run/proxy-state.json
```

## Simulated servers

```powershell
# Terminal 1, stays open. The file lab.pem must not exist yet, so delete it before a restart.
lab serve --state ../MailNetworkLab/run/state.json --cert-out ../MailNetworkLab/run/lab.pem

# Terminal 2
lab control --state ../MailNetworkLab/run/state.json --id mail-cut --enabled true
pinger analyze --host 127.0.0.1 --port 25250 --control-port 25270 --timeout-ms 1000
lab control --state ../MailNetworkLab/run/state.json --id mail-cut --enabled false
```

Expected: `Mail session stalled after TCP`. With the rule `graceful-close`, the server hangs up without a greeting. Expected: `Unclassified connection failure`.

For DNS and TLS faults, use the server name `blocked.test` and the DNS server and certificate of the lab:

```powershell
lab control --state ../MailNetworkLab/run/state.json --id name-missing --enabled true
pinger analyze --host blocked.test --port 25251 --control-port 25271 --tls Implicit `
  --dns 127.0.0.1:25254 --control-dns 127.0.0.1:25274 --pin ../MailNetworkLab/run/lab.pem
lab control --state ../MailNetworkLab/run/state.json --id name-missing --enabled false
```

| Rule | Effect | Expected |
|---|---|---|
| `name-missing` | the DNS server says the name does not exist | `DNS returned NXDOMAIN` |
| `dns-no-reply` | the DNS server does not answer | `DNS query timeout` |
| `cert-changed` | the server shows a different certificate | `TLS certificate rejected` |
| `tls-name` | the connection is cut because of the server name | `TLS negotiation failure` |

`lab control --state <file>` without `--id` opens a console with `list`, `on <rule>`, `off <rule>`, `reset` (all rules off) and `quit`. The README of MailNetworkLab describes all kinds of faults.

## Fault proxy with your real account

Delta Chat connects through a proxy on your own computer, and the proxy creates the faults. Close other programs that use the same accounts folder first.

**1. Start the proxy** in terminal 1. It stays open:

```powershell
lab proxy --state ../MailNetworkLab/run/proxy-state.json
```

**2. Route the account through the proxy.** Start the Delta Chat server in terminal 2 and paste the lines one after the other. Wait for each answer. `5` is the account ID:

```powershell
& $env:DELTACHAT_RPC_SERVER
{"jsonrpc":"2.0","id":1,"method":"batch_get_config","params":[5,["proxy_url","proxy_enabled"]]}
{"jsonrpc":"2.0","id":2,"method":"batch_set_config","params":[5,{"proxy_url":"socks5://127.0.0.1:25300","proxy_enabled":"1"}]}
# Ctrl+C ends the server.
```

The first answer shows the previous setting. **Write it down** if the account already used a proxy (`"proxy_enabled":"1"`).

**3. Switch a fault on and measure:**

```powershell
lab control --state ../MailNetworkLab/run/proxy-state.json --id send-cut --enabled true
kit check --account 5                  # rating drops
lab control --state ../MailNetworkLab/run/proxy-state.json --id send-cut --enabled false
```

**4. Always switch the account back.** Otherwise it has no connection once the proxy is stopped. Start the server again as in step 2 and paste this line, with your previous values instead of `null` if the account used a proxy before:

```text
{"jsonrpc":"2.0","id":1,"method":"batch_set_config","params":[5,{"proxy_url":null,"proxy_enabled":null}]}
```

Available faults: `send-cut`, `receive-cut` and `all-cut` (accepts the connection, then silence), `all-reset` (connection is cut), `flaky` (every second connection fails), `slow-start`, `slow-rate` and `name-fail` (name not found).

## Measurement series with test accounts

Set up the local mail servers first, as described in the README of MailNetworkLab. Use a separate accounts folder.

```powershell
$env:DC_ACCOUNTS_PATH = "<folder>\lab-accounts"
kit lab-setup
kit lab-test --sender 1 --receiver 2 --to "Bob (B)" --label clean --output results.jsonl
kit lab-series --account 1 --to "Bob (B)" --lab-receiver 2 --plan examples/lab-series.json `
  --lab-control ../MailNetworkLab/MailNetworkLab/bin/Release/net10.0/MailNetworkLab.dll `
  --state ../MailNetworkLab/run/ms-state.json --results series.jsonl
```

`lab-setup` creates two test accounts and connects them. `lab-test` measures one message. `lab-series` works through a plan, with a control run before every fault, and writes a summary as Markdown. The [README](../README.md#measurement-series-lab-series) explains every field of the plan and of the summary.

---

# 8. Safety

**What others can see.** The kit protects the content of a message because Delta Chat encrypts it between contacts. It does not hide that you communicate:

| Who | Can see |
|---|---|
| your network operator | connections to your mail server, to `1.1.1.1`, `9.9.9.9` and `matrix.org`, and the DNS query for `example.org` |
| your mail server | that you send, when and to which address |
| whoever has the accounts folder | everything, including keys and messages |

- `check` causes this traffic too. It just sends no message.
- `pinger` contacts all servers in its list. In some places, connections to many foreign mail servers can attract attention. Use `-c` or your own list.
- Port 25 checks with `--mx` can look like spam to a provider.
- The kit does not disguise its traffic. If the use of such tools is itself risky, use tools made for that, such as Tor with bridges.
- Files written with `--output` contain server names, contact-related IDs and times. Delete them if you no longer need them.
- `lab-setup` accepts invalid certificates and therefore only allows an address on your own computer.

**Prepare in time.** In a disruption it is usually too late to add contacts or install tools. Beforehand:

- connect with the contact in Delta Chat and send one test message
- add a second mail server (relay) in Delta Chat, ideally with another provider in another country
- agree on a second tool, for example Briar, and add each other there
- test the USB drive on another computer

---

# 9. All commands and options

`--help` after any command shows the same information.

## Options shared by `kit check`, `kit send` and `kit lab-series`

| Option | Meaning | Default |
|---|---|---|
| `--account <id>` | account used for sending, required | |
| `--server <file>` | Delta Chat server | see [above](#the-delta-chat-server) |
| `--server-folder <folder>` | folder of the Delta Chat server | |
| `--catalog <file>` | list of tools that are only described | `channels.json` next to the program |
| `--probe-timeout <s>` | deadline per measurement, 1 to 60 | 5 |
| `--probe-samples <n>` | samples per server, 1 to 20 | 2 |
| `--reference <ip:port>` | address for the internet check, can be repeated | `1.1.1.1:443`, `9.9.9.9:443` |
| `--reference-name <name>` | name for the DNS check | `example.org` |

## `kit check`

| Option | Meaning |
|---|---|
| `--output <file>` | append the result as a line of JSON |

Exit codes: 0 at least one channel is possible, 2 none, 3 error.

## `kit send`

| Option | Meaning | Default |
|---|---|---|
| `--to <contact>` | recipient, required | |
| `--text <text>` | message, required | |
| `--accept-timeout <s>` | time until a server must accept the message | 60 |
| `--confirm-timeout <s>` | time to wait for the receipt after that | 60 |
| `--poll-ms <ms>` | time between two checks, at least 50 | 500 |
| `--output <file>` | append the result as a line of JSON | |
| `--lab-receiver <id>` | lab only: this account marks the message as read | |

Exit codes: 0 confirmed, 1 accepted, 2 not delivered, 3 error.

## Other `kit` commands

| Command | Purpose |
|---|---|
| `kit smoke-test --account <id> --to <contact>` | immediately sends a real message with a fixed text |
| `kit lab-setup` | creates two connected test accounts |
| `kit lab-test` | measures one message through the lab |
| `kit lab-series` | runs a measurement plan |

## `pinger`

| Option | Meaning | Default |
|---|---|---|
| `-c`, `--country` | only these countries, e.g. `FR,RU` | all |
| `--mx` | also check the servers that receive mail, port 25 | off |
| `-t`, `--timeout` | deadline per attempt in seconds | 8 |
| `-r`, `--retries` | retries after network errors | 1 |
| `-p`, `--parallel` | servers at the same time | 8 |
| `--config <file>` | additional settings | |
| `-v`, `--verbose` | greeting, TLS details and log | off |

Exit codes: 0 all reachable, 1 at least one not, 2 error in the settings, 130 cancelled.

## `pinger analyze`

| Option | Meaning | Default |
|---|---|---|
| `--host`, `--port` | server, required | |
| `--protocol` | `Smtp`, `Imap` or `Pop3` | `Smtp` |
| `--tls` | `None`, `Implicit` or `StartTls` | `None` |
| `--samples` | measurements per path, 1 to 10 | 3 |
| `--timeout-ms` | deadline for DNS and for each connection | 2000 |
| `--dns` | DNS resolver as `ip:port` | the system's |
| `--control-host`, `--control-port`, `--control-dns` | comparison path; missing values are taken from the target | no comparison |
| `--pin <file>` | accept only this certificate (PEM) | normal check |

Use `--tls Implicit` for ports 465, 993 and 995 and `--tls StartTls` for 587, 143 and 110. With the wrong value, a healthy server looks broken.

---

# 10. Troubleshooting

| Message or problem | Reason and solution |
|---|---|
| `The Delta Chat server "..." could not be started` | not found. Pass `--server-folder` or set `DELTACHAT_RPC_SERVER` |
| `... was not found in "<folder>". Searched: ...` | the message lists the places searched; compare them with your folder |
| `Account 5 has no relay configured` | wrong account ID or wrong accounts folder. List the IDs as shown [above](#accounts) |
| `Contact "..." was not found` | use the email address or the contact ID; the contact must exist in this account |
| `The Delta Chat RPC server stopped unexpectedly` | another program is probably using the accounts folder. Close Delta Chat Desktop |
| Delta Chat is `unlikely`, but the app works | the app may use another server or proxy, or the deadline is too short: `--probe-timeout 15` |
| `internet: no`, but the browser works | the reference addresses are blocked. Choose others with `--reference` |
| Briar is `likely`, although the contact is far away | known limit: the kit only sees that there is a local network |
| `accepted, no confirmation` | the recipient has not opened the message or has receipts switched off |
| nothing works after using the fault proxy the account still uses the proxy. Switch it back as in [step 4](#fault-proxy-with-your-real-account) |
| `EmailPinger was not found in "..."` during the build | clone EmailPinger next to this repository, with exactly this folder name |
| `kit` or `pinger` is not recognized | define the [short commands](#build-and-define-short-commands) in this window |
| `pinger` prints almost nothing | the window or the redirected output is too narrow for the table. Widen the window |
