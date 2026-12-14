namespace FoundryMediaMcp;

internal sealed class EnvFileDocument
{
    private readonly string[] lines;
    private readonly string newline;
    private readonly List<(int Index, string Name, string Prefix, string Suffix)> assignments = [];

    internal EnvFileDocument(string text)
    {
        newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var equals = line.IndexOf('=');
            var name = equals < 0 ? "" : line[..equals].Trim();
            if (name.Length == 0 || (!char.IsAsciiLetter(name[0]) && name[0] != '_')
                || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            {
                throw new InvalidOperationException("Only single-line dotenv assignments can be edited.");
            }

            var value = line[(equals + 1)..].TrimStart();
            var suffixStart = value.IndexOf('#');
            if (value.Length > 0 && value[0] is '"' or '\'')
            {
                var parsedValue = FoundrySettings.ParseEnvText(line).GetValueOrDefault(name);
                var end = -1;
                for (var position = 1; position < value.Length; position++)
                {
                    if (value[position] == value[0]
                        && (value[(position + 1)..].TrimStart() is { Length: 0 } or ['#', ..]))
                    {
                        var prefixValue = FoundrySettings.ParseEnvText($"{name}={value[..(position + 1)]}").GetValueOrDefault(name);
                        if (prefixValue == parsedValue)
                        {
                            end = position;
                            break;
                        }
                    }
                }

                if (end < 0)
                {
                    throw new InvalidOperationException("Multiline or unsupported quoted values cannot be edited.");
                }

                suffixStart = end + 1;
            }

            var suffix = suffixStart < 0 ? "" : value[suffixStart..];
            if (suffix.TrimStart().StartsWith('#'))
            {
                suffix = " " + suffix.TrimStart();
            }
            else
            {
                suffix = "";
            }

            assignments.Add((index, name, line[..(equals + 1)], suffix));
        }

        Values = FoundrySettings.ParseEnvText(text);
    }

    internal IReadOnlyDictionary<string, string> Values { get; }

    internal string Update(IReadOnlyDictionary<string, string> values)
    {
        var updated = (string[])lines.Clone();
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (index, name, prefix, suffix) in assignments)
        {
            if (!values.TryGetValue(name, out var value))
            {
                continue;
            }

            present.Add(name);
            if (Values.GetValueOrDefault(name) != value)
            {
                updated[index] = prefix + EncodeValue(value) + suffix;
            }
        }

        var content = string.Join(newline, updated);
        foreach (var (name, value) in values)
        {
            if (!present.Contains(name))
            {
                if (content.Length > 0 && !content.EndsWith('\n'))
                {
                    content += newline;
                }

                content += $"{name}={EncodeValue(value)}{newline}";
            }
        }

        // Verify against the same parser as the server, including untouched variables.
        var parsed = FoundrySettings.ParseEnvText(content);
        var expected = new Dictionary<string, string>(Values, StringComparer.Ordinal);
        foreach (var (name, value) in values)
        {
            expected[name] = value;
        }

        if (parsed.Count != expected.Count || expected.Any(pair => parsed.GetValueOrDefault(pair.Key) != pair.Value))
        {
            throw new InvalidOperationException("The edited configuration did not round-trip.");
        }

        return content;
    }

    internal static bool TryEncodeValue(string value, out string encoded)
    {
        encoded = "";
        if (value.Any(char.IsControl))
        {
            return false;
        }

        foreach (var candidate in new[] { $"'{value}'", $"\"{value}\"", value })
        {
            try
            {
                var parsed = FoundrySettings.ParseEnvText($"VALUE={candidate}\n");
                if (parsed.Count == 1 && parsed.GetValueOrDefault("VALUE") == value)
                {
                    encoded = candidate;
                    return true;
                }
            }
            catch (InvalidOperationException)
            {
                // Try another quoting form without ever reporting the secret value.
            }
        }

        return false;
    }

    private static string EncodeValue(string value) =>
        TryEncodeValue(value, out var encoded) ? encoded : throw new InvalidOperationException("Value cannot be encoded safely.");
}
