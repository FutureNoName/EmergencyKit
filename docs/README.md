# Documentation

The emergency kit helps people keep exchanging short messages when their connection is disrupted. It measures the network, rates which channel is most likely to work, sends over it and checks what happened to the message.

```text
measure  →  interpret  →  rate  →  send  →  verify  →  next channel or suggestions
```

| Document | Read it when you want to |
|---|---|
| [Usage](usage.md) | set the kit up, send a message, understand the output, run the lab |
| [Extending](extending.md) | add a tool, a channel, a measurement, a server or a test |
| [Architecture](architecture.md) | know how it is built, why it is built this way and where its limits are |

Other texts in this repository:

| Document | Content |
|---|---|
| [Measurement series](measurement-series.md) | result of a real measurement series |
| [`README.md`](../README.md) | details of rating, sending and the lab commands |
| [`CHANGELOG.md`](../CHANGELOG.md) | what changed and when |

EmailPinger and MailNetworkLab are separate repositories with their own READMEs. How they fit together is in the [main README](../README.md#get-started).

## What it is, and what it is not

- It is a **proof of concept**. It shows that measuring before sending works. It is not a finished product.
- It **improves the odds** of getting a message through. It does not guarantee delivery.
- Only **Delta Chat** can send so far. Matrix, Briar and Meshtastic are rated and suggested, not operated.
- It shows **where** a connection fails. It cannot prove **who** or what caused it.
- It does **not hide** that you are measuring or using Delta Chat. Read [Safety](usage.md#8-safety) before you use it where that could be a problem.
