using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Autodesk.AutoCAD.DatabaseServices;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

// metadata en geometrie binnen dezelfde transactie
internal static class LegendStore
{
    internal const string RegistryRoot = "NLCSLEGENDA_REGISTRY";
    private const string RegistryKey = "REGISTRY";
    private const int ChunkSize = 127;
    private static readonly ConditionalWeakTable<Transaction, ReadState> Validated = new();
    private sealed record ReadState(ObjectId Record, LegendRegistry Registry, HashSet<string> Ids);

    private static Xrecord? Record(Database db, Transaction tr)
    {
        var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
        if (!nod.Contains(RegistryRoot)) return null;
        var root = (DBDictionary)tr.GetObject(nod.GetAt(RegistryRoot), OpenMode.ForRead);
        if (!root.Contains(RegistryKey)) throw new NotSupportedException("De legendaregistratie ontbreekt.");
        return (Xrecord)tr.GetObject(root.GetAt(RegistryKey), OpenMode.ForRead);
    }

    public static LegendRegistry Load(Database db, Transaction tr) => Load(db, tr, out _);

    internal static LegendRegistry Load(Database db, Transaction tr, out long bytes)
    {
        var record = Record(db, tr);
        bytes = 0;
        var registry = new LegendRegistry();
        if (record is not null)
        {
            var text = new StringBuilder();
            using var packed = new MemoryStream();
            using var data = record.Data ?? throw new NotSupportedException("Lege legendaregistratie.");
            foreach (TypedValue value in data)
            {
                if (value.TypeCode == (int)DxfCode.BinaryChunk && value.Value is byte[] part && text.Length == 0)
                    packed.Write(part);
                else if (value.TypeCode == (int)DxfCode.Text && value.Value is string s && packed.Length == 0)
                    text.Append(s);
                else throw new NotSupportedException("Onbekende gegevens in de legendaregistratie.");
            }
            try
            {
                if (packed.Length > 0)
                {
                    bytes = packed.Length;
                    registry = LegendArchive.Unpack(packed.GetBuffer().AsSpan(0, (int)bytes));
                }
                else
                {
                    string json = text.ToString();
                    bytes = Encoding.UTF8.GetByteCount(json);
                    if (!LegendRegistry.TryParse(json, out registry, out string error))
                        throw new NotSupportedException("Ongeldige legendaregistratie. " + error);
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or ArgumentException)
            {
                throw new NotSupportedException("De legendagegevens zijn onleesbaar. " + ex.Message, ex);
            }
        }
        Validated.AddOrUpdate(tr, new(record?.ObjectId ?? ObjectId.Null, registry, registry.Legends.Select(l => l.Id).ToHashSet()));
        return registry;
    }

    internal static IReadOnlySet<string> StoredIds(Database db, Transaction tr, LegendRegistry registry) =>
        Validated.TryGetValue(tr, out var state) && state.Registry == registry ? state.Ids
            : Load(db, tr).Legends.Select(l => l.Id).ToHashSet();

    public static void Save(Database db, Transaction tr, LegendRegistry registry)
    {
        var existing = Record(db, tr);
        if (existing is not null && (!Validated.TryGetValue(tr, out var state)
            || state.Registry != registry || state.Record != existing.ObjectId))
            Load(db, tr);

        var bytes = LegendArchive.Pack(registry);
        var chunks = new TypedValue[(bytes.Length + ChunkSize - 1) / ChunkSize];
        for (int i = 0; i < chunks.Length; i++)
            chunks[i] = new TypedValue((int)DxfCode.BinaryChunk, bytes[(i * ChunkSize)..Math.Min(bytes.Length, (i + 1) * ChunkSize)]);
        using var buffer = new ResultBuffer(chunks);
        if (existing is null)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
            using var root = new DBDictionary();
            nod.SetAt(RegistryRoot, root);
            tr.AddNewlyCreatedDBObject(root, true);
            using var record = new Xrecord();
            root.SetAt(RegistryKey, record);
            tr.AddNewlyCreatedDBObject(record, true);
            record.Data = buffer;
        }
        else
        {
            existing.UpgradeOpen();
            existing.Data = buffer;
        }
        Validated.Remove(tr);
    }
}
