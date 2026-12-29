> Run on 2026-12-15 in a Linux test environment with two test accounts (alice@ru.lab, bob@fr.lab), local Postfix and Dovecot 2.3 (adapted configuration), plan `examples/lab-series.json`, reference endpoint local instead of internet. The program printed German at that time; the texts were translated afterwards, the measured values are unchanged.

# Measurement series lab-series-20261215T225438Z

EmergencyKit 1.0.0.0, 18 runs, start 2026-12-15 22:54:39Z, end 2026-12-15 22:57:42Z.
Times in seconds as median [min–max] over the runs in which the step happened; n = number of those runs.

## Delivery

| Scenario | Run | n | confirmed | accepted only | not delivered | Acceptance | Arrival | Confirmation | arrived later | Recovery time arrival | confirmed later | Recovery time confirmation | Duplicates |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| clean | measurement | 2 | 2 | 0 | 0 | 0.16 [0.13–0.20] (n=2) | 0.74 [0.70–0.78] (n=2) | 1.41 [1.29–1.53] (n=2) | 0 | – | 0 | – | 0 |
| tcp-reject | control | 2 | 2 | 0 | 0 | 0.15 [0.13–0.16] (n=2) | 0.72 [0.69–0.74] (n=2) | 1.32 [1.30–1.33] (n=2) | 0 | – | 0 | – | 0 |
| tcp-reject | measurement | 2 | 0 | 0 | 2 | – | – | – | 0 | – | 0 | – | 0 |
| tls-reset | control | 2 | 2 | 0 | 0 | 0.15 [0.13–0.18] (n=2) | 0.73 [0.70–0.76] (n=2) | 1.34 [1.31–1.37] (n=2) | 0 | – | 0 | – | 0 |
| tls-reset | measurement | 2 | 0 | 0 | 2 | – | – | – | 0 | – | 0 | – | 0 |
| flaky | control | 2 | 2 | 0 | 0 | 0.11 [0.09–0.12] (n=2) | 0.68 [0.66–0.70] (n=2) | 1.30 [1.30–1.31] (n=2) | 0 | – | 0 | – | 0 |
| flaky | measurement | 2 | 1 | 0 | 1 | 0.14 [0.14–0.14] (n=1) | 0.73 [0.73–0.73] (n=1) | 1.35 [1.35–1.35] (n=1) | 1 | 60.48 [60.48–60.48] (n=1) | 1 | 61.30 [61.30–61.30] (n=1) | 0 |
| receive-cut | control | 2 | 2 | 0 | 0 | 0.12 [0.12–0.12] (n=2) | 0.69 [0.69–0.69] (n=2) | 1.31 [1.29–1.34] (n=2) | 0 | – | 0 | – | 0 |
| receive-cut | measurement | 2 | 0 | 2 | 0 | 0.12 [0.12–0.12] (n=2) | 0.70 [0.69–0.71] (n=2) | – | 0 | – | 2 | 0.17 [0.06–0.28] (n=2) | 0 |

"… later": the step only happened after the disturbance was lifted; the recovery time counts from that moment.

## Prediction and result (Delta Chat, all runs)

| Rating | confirmed | accepted only | not delivered | not tried |
|---|---|---|---|---|
| Likely | 10 | 0 | 0 | 0 |
| Possible | 1 | 2 | 1 | 0 |
| Unlikely | 0 | 0 | 0 | 4 |

## Comparison with the control (OONI scheme)

blocking: failure class that only occurred in the measurement (dns, tcp_ip, http-failure = TLS/mail protocol); false = no sign; unclear = control was missing or unstable. accessible = all samples of the measurement succeeded.

| Scenario | Server | Route | blocking | accessible | unstable measurements |
|---|---|---|---|---|---|
| clean | proxy 127.0.0.1:25300 | direct | false ×2 | 2/2 | 0 |
| clean | SMTP 127.0.0.1:465 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| clean | IMAP 127.0.0.1:993 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| tcp-reject | proxy 127.0.0.1:25300 | direct | false ×2 | 2/2 | 0 |
| tcp-reject | SMTP 127.0.0.1:465 | socks5://127.0.0.1:25300 | tcp_ip ×2 | 0/2 | 0 |
| tcp-reject | IMAP 127.0.0.1:993 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| tls-reset | proxy 127.0.0.1:25300 | direct | false ×2 | 2/2 | 0 |
| tls-reset | SMTP 127.0.0.1:465 | socks5://127.0.0.1:25300 | http-failure ×2 | 0/2 | 0 |
| tls-reset | IMAP 127.0.0.1:993 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| flaky | proxy 127.0.0.1:25300 | direct | false ×2 | 2/2 | 0 |
| flaky | SMTP 127.0.0.1:465 | socks5://127.0.0.1:25300 | http-failure ×2 | 0/2 | 2 |
| flaky | IMAP 127.0.0.1:993 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| receive-cut | proxy 127.0.0.1:25300 | direct | false ×2 | 2/2 | 0 |
| receive-cut | SMTP 127.0.0.1:465 | socks5://127.0.0.1:25300 | false ×2 | 2/2 | 0 |
| receive-cut | IMAP 127.0.0.1:993 | socks5://127.0.0.1:25300 | http-failure ×2 | 0/2 | 0 |

## Validity

All control runs were delivered and confirmed: deviations in the measured runs are caused by the rules.
