# ADR-0018: Separate the Terminal Account from the Privileged Operations Account

Status: accepted by the user on 2026-12-18.

## Context

An AI client typed `sudo rpm -Uvh` into an interactive terminal (`ssh_terminal_send`) and changed a production package outside the dedicated operations. The terminal sends raw input, so no client-side check can reliably stop that: encoding, aliases, scripts and input split across sends all pass a text check.

Limiting sudo with sudoers commands does not help either. Most dedicated operations run a fixed root script as `sudo -n sh -c "printf %s '<base64>' | base64 -d | sh -s -- ..."`. Allowing that command allows any root command, and forbidding it breaks the dedicated operations, so sudoers cannot tell a dedicated operation from sudo typed in the terminal.

## Decision

Separate the accounts on the server and make KelpieSSH keep terminals off the privileged one.

- The terminal account (for example `alma`) has no sudo rights.
- A separate account (for example `kelpieops`) holds sudo rights and is used only by a profile that sets `"Terminal": { "Enabled": false }`. `ssh_terminal_open` refuses such a profile, so its rights are reached only through the dedicated operations, with their allowlists, checks, confirmations and audit.
- `Terminal.Enabled` defaults to `true`, so existing profiles keep working. It is part of the trusted authorization snapshot: disabling the terminal is a privilege reduction, and enabling it again is a privilege expansion that needs explicit administrator confirmation on `profile_reload`.
- `ssh_terminal_send` also checks input before sending and refuses obvious dangerous operations (root shells, package install/update/removal, kernel and boot changes, reboot/shutdown, service stop/restart). This is an accident guard only, not a security boundary.
- Every terminal input is written to `kelpiemcp.log` after masking: secret assignments such as `--password=` are replaced with `***`, input typed at a password or passphrase prompt is not recorded (length and a hash prefix only), control characters are escaped and long input is truncated.

## Alternatives

- Text checks in `ssh_terminal_send` as the only control: rejected because they are bypassable.
- sudoers command allowlists for the existing account: rejected for the reason above.
- Disabling terminals entirely: rejected because read-only investigation through the terminal is still useful on the unprivileged account.

## Migration and compatibility

No profile changes are required. To adopt the separation, create the privileged account on the server, add a profile for it with `Terminal.Enabled` set to `false`, verify the dedicated operations through it, and only then remove sudo from the terminal account. Keep a working session open until the new profile is verified.

## Validation

Tests cover the refused terminal open, the default, profile parsing, the authorization snapshot comparison in both directions, refused and allowed terminal input, and audit masking.
