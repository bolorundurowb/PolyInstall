using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace PolyInstall.Core.Build.Manifest;

/// <summary>
/// Deserialises untyped <see cref="Dictionary{TKey, TValue}"/> task parameter maps without reflection,
/// preserving scalar strings, nested sequences, nested mappings, and YAML aliases under trimming and Native AOT.
/// </summary>
internal sealed class UntypedParametersYamlTypeConverter : IYamlTypeConverter
{
    public bool Accepts(Type type) => type == typeof(Dictionary<string, object?>);

    public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
    {
        var anchors = new Dictionary<AnchorName, object?>();
        return ReadValue(parser, anchors);
    }

    public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
    {
        throw new NotSupportedException("Serialising untyped task parameters to YAML is not supported.");
    }

    private static object? ReadValue(IParser parser, Dictionary<AnchorName, object?> anchors)
    {
        if (parser.Accept<Scalar>(out var scalar))
        {
            parser.MoveNext();
            var value = IsNullScalar(scalar) ? null : scalar.Value;
            RegisterAnchor(scalar.Anchor, value, anchors);
            return value;
        }

        if (parser.Accept<AnchorAlias>(out var alias))
        {
            parser.MoveNext();
            if (anchors.TryGetValue(alias.Value, out var target))
                return target;
            throw new YamlException(alias.Start, alias.End, $"Unknown YAML alias '*{alias.Value}'.");
        }

        if (parser.Accept<MappingStart>(out var mappingStart))
        {
            parser.MoveNext();
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            RegisterAnchor(mappingStart.Anchor, map, anchors);
            while (!parser.Accept<MappingEnd>(out _))
            {
                var keyScalar = parser.Consume<Scalar>();
                map[keyScalar.Value] = ReadValue(parser, anchors);
            }
            parser.MoveNext();
            return map;
        }

        if (parser.Accept<SequenceStart>(out var sequenceStart))
        {
            parser.MoveNext();
            var list = new List<object?>();
            RegisterAnchor(sequenceStart.Anchor, list, anchors);
            while (!parser.Accept<SequenceEnd>(out _))
                list.Add(ReadValue(parser, anchors));
            parser.MoveNext();
            return list;
        }

        var unexpected = parser.Current;
        throw new YamlException(
            unexpected?.Start ?? Mark.Empty,
            unexpected?.End ?? Mark.Empty,
            $"Unexpected YAML node '{unexpected?.GetType().Name ?? "EOF"}' in task parameters.");
    }

    private static bool IsNullScalar(Scalar scalar)
    {
        if (scalar.Style != ScalarStyle.Plain)
            return false;
        return scalar.Value.Length == 0
               || scalar.Value.Equals("null", StringComparison.OrdinalIgnoreCase)
               || scalar.Value == "~";
    }

    private static void RegisterAnchor(AnchorName anchor, object? value, Dictionary<AnchorName, object?> anchors)
    {
        if (!anchor.IsEmpty)
            anchors[anchor] = value;
    }
}
