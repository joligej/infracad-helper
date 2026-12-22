using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NlcsLegenda.Core;

public static class LegendArchive
{
    private const int MaxSize = 512 * 1024 * 1024;
    private const int HeaderSize = 40;

    // eerste vermelding volledig, daarna het volgnummer binnen deze tekening
    private sealed class SourceTable : JsonConverter<LegendSource>
    {
        private readonly Dictionary<LegendSource, int> _indices = new();
        private readonly List<LegendSource> _sources = new();

        public override void Write(Utf8JsonWriter writer, LegendSource value, JsonSerializerOptions options)
        {
            if (_indices.TryGetValue(value, out int index))
            {
                writer.WriteNumberValue(index);
                return;
            }
            _indices.Add(value, _indices.Count);
            writer.WriteStartArray();
            writer.WriteStringValue(value.Id);
            writer.WriteStringValue(value.Layer);
            writer.WriteNumberValue((int)value.Type);
            writer.WriteStringValue(value.Symbol);
            writer.WriteNumberValue((int)value.Status);
            writer.WriteStringValue(value.DrawingId);
            writer.WriteStringValue(value.SourceHandle);
            writer.WriteEndArray();
        }

        public override LegendSource Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int index)
                && (uint)index < (uint)_sources.Count) return _sources[index];
            if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Ongeldige bronverwijzing.");
            var source = new LegendSource(Text(ref reader), Text(ref reader), (NlcsDrawType)Number(ref reader),
                Text(ref reader), (NlcsStatus)Number(ref reader))
            {
                DrawingId = Text(ref reader), SourceHandle = Text(ref reader)
            };
            if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray || !source.IsValid)
                throw new JsonException("Onvolledige bronverwijzing.");
            _sources.Add(source);
            return source;
        }

        private static string Text(ref Utf8JsonReader reader) =>
            reader.Read() && reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException();

        private static int Number(ref Utf8JsonReader reader) =>
            reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int n) ? n : throw new JsonException();
    }

    private static JsonSerializerOptions Options() => new(LegendSettings.JsonOptions)
    {
        WriteIndented = false, IgnoreReadOnlyProperties = true, Converters = { new SourceTable() }
    };

    public static byte[] Pack(LegendRegistry registry)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(registry, Options());
        if (json.Length > MaxSize) throw new InvalidDataException("Te veel legendagegevens voor één tekening.");
        var buffer = new byte[HeaderSize + BrotliEncoder.GetMaxCompressedLength(json.Length)];
        "NLC1"u8.CopyTo(buffer);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4), json.Length);
        if (!BrotliEncoder.TryCompress(json, buffer.AsSpan(HeaderSize), out int size, quality: 4, window: 22))
            throw new InvalidDataException("Comprimeren van de legendagegevens mislukt.");
        SHA256.HashData(buffer.AsSpan(HeaderSize, size), buffer.AsSpan(8, 32));
        return buffer[..(HeaderSize + size)];
    }

    public static LegendRegistry Unpack(ReadOnlySpan<byte> data)
    {
        if (data.Length <= HeaderSize || !data.StartsWith("NLC1"u8))
            throw new InvalidDataException("Onbekend opslagformaat voor legenda's.");
        int size = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        var payload = data[HeaderSize..];
        if (size is <= 0 or > MaxSize || !SHA256.HashData(payload).AsSpan().SequenceEqual(data.Slice(8, 32)))
            throw new InvalidDataException("De opgeslagen legendagegevens zijn beschadigd.");
        var json = new byte[size];
        using var decoder = new BrotliDecoder();
        if (decoder.Decompress(payload, json, out int read, out int written) != System.Buffers.OperationStatus.Done
            || read != payload.Length || written != size)
            throw new InvalidDataException("De opgeslagen legendagegevens zijn onvolledig.");
        var registry = JsonSerializer.Deserialize<LegendRegistry>(json, Options());
        if (registry is null || !registry.IsSupported) throw new JsonException("Onbekende legendaversie.");
        registry.Normalize();
        return registry;
    }

    public static int SourceBytes(IReadOnlyList<LegendSource> sources)
    {
        if (sources.Count == 0) return 0;
        var json = JsonSerializer.SerializeToUtf8Bytes(sources, Options());
        var buffer = new byte[BrotliEncoder.GetMaxCompressedLength(json.Length)];
        if (!BrotliEncoder.TryCompress(json, buffer, out int size, quality: 4, window: 22))
            throw new InvalidDataException("Brontabel comprimeren mislukt.");
        return size;
    }

    public static IEnumerable<LegendSource> Sources(LegendDefinition legend) =>
        legend.Rows.Concat(legend.ApprovedRows).SelectMany(r => r.Sources)
            .Concat(legend.Settings.SourceRows.Concat(legend.Settings.FinalSourceRows).SelectMany(r => r.Sources))
            .Concat(legend.Settings.RowChoices.SelectMany(c => c.Sources))
            .Concat(legend.Settings.ManualEntries.SelectMany(m => m.LinkedSources));
}
