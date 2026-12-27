# Security Policy

## Supported Versions

| Version | Supported |
| ------- | --------- |
| 1.0.x   | Yes       |

## Credential Handling

- Asanak SMS Panel does **not** hardcode or transmit any credentials to third parties.
- Requests are sent exclusively over HTTPS (TLS 1.2 enforced) to the configured Asanak webservice endpoint (`https://sms.asanak.ir/webservice` by default).
- User passwords saved locally in `%AppData%\AsanakSmsPanel\state.json` are protected using **Windows DPAPI** (`DataProtectionScope.CurrentUser`).

## Reporting a Vulnerability

If you discover a security issue, please do **not** open a public issue with sensitive details. Instead, use GitHub Security Advisories (Private Vulnerability Reporting) on this repository and include steps to reproduce the issue.
