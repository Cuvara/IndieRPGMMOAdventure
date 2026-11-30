using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Cuvara.ContentBuild
{
    public static class ContentManifestWriter
    {
        public const int MaxBytes = 1024 * 1024;
        public static void ValidateIdentity(string game, string version)
        {
            if (game == null || game.Length < 2 || game.Length > 64 || !Regex.IsMatch(game, @"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z"))
                throw new ArgumentException("Invalid content game slug.");
            if (version == null || version.Length < 1 || version.Length > 128 || version.Contains("..") || !Regex.IsMatch(version, @"\A[A-Za-z0-9][A-Za-z0-9._-]*\z"))
                throw new ArgumentException("Invalid content version.");
        }

        public static string Write(string game, string contentVersion, IEnumerable<(string key, IEnumerable<string> labels)> entries)
        {
            ValidateIdentity(game, contentVersion);
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var keys = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.key)) continue;
                if (entry.key.Length > 256) throw new ArgumentException("Addressable key exceeds 256 characters.");
                if (!keys.TryGetValue(entry.key, out var labels))
                {
                    labels = new SortedSet<string>(StringComparer.Ordinal);
                    keys.Add(entry.key, labels);
                    if (keys.Count > 20000) throw new ArgumentException("Manifest exceeds 20000 keys.");
                }
                if (entry.labels == null) continue;
                foreach (var label in entry.labels)
                {
                    if (label == null || label.Length > 256) throw new ArgumentException("Invalid label or label exceeds 256 characters.");
                    labels.Add(label);
                    if (labels.Count > 100) throw new ArgumentException("Addressable key exceeds 100 labels.");
                }
            }
            var json = new StringBuilder("{\"schema\":\"cuvara.addressables-manifest/1\",\"game\":");
            Quote(json, game); json.Append(",\"contentVersion\":"); Quote(json, contentVersion); json.Append(",\"keys\":[");
            var first = true;
            foreach (var item in keys)
            {
                if (!first) json.Append(','); first = false;
                json.Append("{\"key\":"); Quote(json, item.Key); json.Append(",\"labels\":[");
                var firstLabel = true;
                foreach (var label in item.Value) { if (!firstLabel) json.Append(','); firstLabel = false; Quote(json, label); }
                json.Append("]}");
            }
            json.Append("]}\n");
            var result = json.ToString();
            if (Encoding.UTF8.GetByteCount(result) > MaxBytes) throw new ArgumentException("Manifest exceeds 1 MiB.");
            return result;
        }

        private static void Quote(StringBuilder output, string value)
        {
            output.Append('"');
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': output.Append("\\\""); break;
                    case '\\': output.Append("\\\\"); break;
                    case '\b': output.Append("\\b"); break;
                    case '\f': output.Append("\\f"); break;
                    case '\n': output.Append("\\n"); break;
                    case '\r': output.Append("\\r"); break;
                    case '\t': output.Append("\\t"); break;
                    default:
                        if (c < 0x20 || char.IsSurrogate(c)) output.Append("\\u").Append(((int)c).ToString("x4"));
                        else output.Append(c);
                        break;
                }
            }
            output.Append('"');
        }
    }
}
