using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace KelpieMCPServer;

/// <summary>
/// Checks raw terminal input before it is sent and prepares the audit form of that input.
/// </summary>
/// <remarks>
/// The check stops obvious dangerous operations typed into an interactive terminal and points to the dedicated
/// operations. It is an accident guard only: encoding, aliases, scripts or splitting input across sends can bypass it.
/// Server-side separation of accounts (a sudo-less terminal account) is the actual control.
/// </remarks>
internal static class TerminalInputGuard
{
    private const int MaxAuditLength = 512;
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(200);

    // A command word only counts at a command position: line start, after a separator, inside $( or `, or after a
    // wrapper such as sudo or env. This keeps paths and file names such as /var/log/reboot.log from matching.
    private const string CommandPosition = @"(?:^\s*|[;&|(`]\s*|\$\(\s*|\b(?:sudo|doas|exec|nohup|env|command|time|nice|xargs)\s+(?:-\S*\s+|\w+=\S*\s+)*)";

    private static readonly (Regex Pattern, string Reason)[] DeniedOperations =
    [
        (Create(@"\bsudo\s+(?:-\S*\s+)*-[a-z]*[is]\b|\bsudo\s+(?:-\S*\s+)*(?:su|bash|sh|zsh|dash|ksh)\b|" + CommandPosition + @"su(?:\s|$)"), "root shell"),
        (Create(CommandPosition + @"rpm\s+(?:-\S*\s+)*?(?:-[iUFe][a-zA-Z]*|--(?:install|upgrade|freshen|erase|reinstall))\b"), "package install, update or removal"),
        (Create(CommandPosition + @"(?:dnf|yum|microdnf|apt|apt-get|aptitude|zypper|pacman|apk|xbps-install|xbps-remove)\s+(?:-\S*\s+)*(?:install|reinstall|update|upgrade|downgrade|remove|erase|autoremove|purge|dist-upgrade|full-upgrade|swap|distro-sync|add|del|in|rm|up|dup|-S\w*|-R\w*|-U\w*)\b|" + CommandPosition + @"xbps-(?:install|remove)\b"), "package install, update or removal"),
        (Create(CommandPosition + @"(?:grubby|kernel-install|grub2?-mkconfig|grub2?-install|grub2?-set-default|dracut|efibootmgr|mkinitcpio|update-grub)\b"), "kernel or boot configuration"),
        (Create(CommandPosition + @"(?:reboot|shutdown|poweroff|halt|kexec)\b|" + CommandPosition + @"t?init\s+[06]\b"), "reboot or shutdown"),
        (Create(CommandPosition + @"systemctl\s+(?:-\S*\s+)*(?:stop|restart|try-restart|reload-or-restart|try-reload-or-restart|kill|disable|mask|isolate|reboot|poweroff|halt|kexec|emergency|rescue|default|soft-reboot)\b"), "service stop, restart or system state change"),
    ];

    private static readonly Regex SecretAssignment = Create(
        @"(?<key>(password|passwd|passphrase|secret|token|api[_-]?key|access[_-]?key)\S*?\s*[=:]\s*|--(password|passphrase|token|secret)(=|\s+))(?<value>""[^""]*""|'[^']*'|\S+)");

    private static readonly Regex SecretPrompt = Create(@"(password|passphrase|パスワード|verification code|one-time|otp)[^\n]*[:：]\s*$");

    /// <summary>
    /// Returns the reason when the input contains a dangerous operation, otherwise null.
    /// </summary>
    /// <param name="input">The raw terminal input.</param>
    internal static string? FindDeniedOperation(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return null;
        }

        foreach (var (pattern, reason) in DeniedOperations)
        {
            try
            {
                if (pattern.IsMatch(input))
                {
                    return reason;
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // Input that cannot be checked in time is refused rather than sent unchecked.
                return "input could not be checked";
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the form of the input that may be written to the audit log.
    /// </summary>
    /// <param name="input">The raw terminal input.</param>
    /// <param name="screenBeforeInput">The visible screen text before the input was sent.</param>
    internal static string ToAuditText(string input, string screenBeforeInput)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant()[..16];
        if (IsSecretPrompt(screenBeforeInput))
        {
            // Text typed at a password or code prompt is never written; only its length and hash prefix are kept.
            return $"[redacted: typed at a secret prompt] length={input.Length} sha256={hash}";
        }

        string masked;
        try
        {
            masked = SecretAssignment.Replace(input, match => match.Groups["key"].Value + "***");
        }
        catch (RegexMatchTimeoutException)
        {
            return $"[redacted: input could not be checked] length={input.Length} sha256={hash}";
        }

        var printable = new StringBuilder(Math.Min(masked.Length, MaxAuditLength));
        foreach (var character in masked)
        {
            if (printable.Length >= MaxAuditLength)
            {
                break;
            }

            printable.Append(character switch
            {
                '\r' => "\\r",
                '\n' => "\\n",
                '\t' => "\\t",
                _ when char.IsControl(character) => $"\\x{(int)character:x2}",
                _ => character.ToString(),
            });
        }

        var truncated = masked.Length > MaxAuditLength ? " (truncated)" : string.Empty;
        return $"\"{printable}\"{truncated} length={input.Length} sha256={hash}";
    }

    private static bool IsSecretPrompt(string screenBeforeInput)
    {
        var lastLine = screenBeforeInput
            .Split('\n')
            .Select(line => line.TrimEnd('\r', ' '))
            .LastOrDefault(line => line.Length > 0) ?? string.Empty;
        try
        {
            return SecretPrompt.IsMatch(lastLine);
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }

    private static Regex Create(string pattern)
    {
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline, MatchTimeout);
    }
}
