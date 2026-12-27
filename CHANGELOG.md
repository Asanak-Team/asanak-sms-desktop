# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-27

### Added
- Standalone WPF desktop client for Asanak SMS `v2rest` webservice (.NET Framework 4.6.2).
- Single, group, and P2P (`p2psendsms`) SMS sending with live character/part counter and blacklist options.
- Template/pattern SMS sending (`template` / `templatelist`) with automatic `{{placeholder}}` extraction and batch Excel import.
- Built-in Persian calendar SMS scheduler (`SmsSchedulerService`) for single and group scheduled jobs.
- Delivery status lookup (`msgstatus`) with Persian descriptions for status codes.
- Credit and Rial credit queries (`getcredit`, `getrialcredit`).
- Zero-dependency Excel/CSV import & export service with column picker dialog.
- Atomic local state persistence (`%AppData%\AsanakSmsPanel\state.json`) with Windows DPAPI password protection.
- Operation log viewer (up to 250 entries with raw JSON inspection).
- Modern RTL Persian UI with embedded Vazirmatn fonts.
- GitHub Actions workflow, issue templates, and standard repository documentation.
