using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Meitou.Simulation;

namespace StealthRebalanced.Perception;

/// <summary>
/// Durable last-known-position evidence. A record is updated only by a confirmed native visual sense;
/// loss of sight never moves the remembered position.
/// </summary>
public readonly record struct LastKnownPositionRecord(
    LastingId Observer,
    LastingId Target,
    long SeenTick,
    Vector3 Position,
    bool InvestigationIssued = false,
    bool WarningIssued = false,
    long InspectionStartedTick = -1,
    bool InspectionCompleted = false,
    int WarningCount = 0,
    bool SightLostAfterWarning = false,
    bool AttackIssued = false);

public sealed class LastKnownPositionJournal
{
    public const int Capacity = 256;
    private const int SaveMagic = 0x53524C50; // "SRLP"
    private const int SaveVersion = 5;
    private readonly List<LastKnownPositionRecord> _records = new(Capacity);

    public int Count => _records.Count;
    public IReadOnlyList<LastKnownPositionRecord> Records => _records;

    public bool ObserveVisual(LastingId observer, LastingId target, long tick, Vector3 position, bool seen)
    {
        if (!seen)
            return false;
        if (observer.IsNone || target.IsNone)
            return false;
        if (tick < 0 || !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            return false;

        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index >= 0)
        {
            if (_records[index].SeenTick > tick)
                return false;
            var previous = _records[index];
            _records[index] = new(observer, target, tick, position, InvestigationIssued: false, WarningIssued: previous.WarningIssued, InspectionStartedTick: -1, InspectionCompleted: false, WarningCount: previous.WarningCount, SightLostAfterWarning: previous.SightLostAfterWarning, AttackIssued: previous.AttackIssued);
            return true;
        }

        if (_records.Count == Capacity)
            _records.RemoveAt(0);
        _records.Add(new(observer, target, tick, position));
        return true;
    }

    public bool TryGet(LastingId observer, LastingId target, out LastKnownPositionRecord record)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0)
        {
            record = default;
            return false;
        }

        record = _records[index];
        return true;
    }


    public bool TryMarkInvestigationIssued(LastingId observer, LastingId target)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].InvestigationIssued)
            return false;
        _records[index] = _records[index] with { InvestigationIssued = true };
        return true;
    }

    public bool TryStartInspection(LastingId observer, LastingId target, long tick)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].InspectionStartedTick >= 0 || tick < 0)
            return false;
        _records[index] = _records[index] with { InspectionStartedTick = tick };
        return true;
    }

    public bool TryCompleteInspection(LastingId observer, LastingId target)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].InspectionStartedTick < 0 || _records[index].InspectionCompleted)
            return false;
        _records[index] = _records[index] with { InspectionCompleted = true };
        return true;
    }

    public bool TryGetWarningCount(LastingId observer, LastingId target, out int count)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        count = index >= 0 ? _records[index].WarningCount : 0;
        return index >= 0;
    }

    public bool TryMarkWarningIssued(LastingId observer, LastingId target)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].WarningCount >= 2)
            return false;
        var record = _records[index];
        if (record.WarningCount == 1 && !record.SightLostAfterWarning)
            return false;
        _records[index] = record with
        {
            WarningIssued = true,
            WarningCount = record.WarningCount + 1,
            SightLostAfterWarning = false
        };
        return true;
    }

    public bool TryMarkAttackIssued(LastingId observer, LastingId target)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].AttackIssued || _records[index].WarningCount != 2 || !_records[index].SightLostAfterWarning)
            return false;
        _records[index] = _records[index] with { WarningCount = 3, AttackIssued = true, SightLostAfterWarning = false };
        return true;
    }

    public bool TryMarkSightLost(LastingId observer, LastingId target)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0 || _records[index].WarningCount == 0 || _records[index].SightLostAfterWarning)
            return false;
        _records[index] = _records[index] with { SightLostAfterWarning = true };
        return true;
    }

    public void Write(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveMagic);
        writer.Write(SaveVersion);
        writer.Write(_records.Count);
        foreach (var record in _records)
        {
            writer.Write(record.Observer.Value);
            writer.Write(record.Target.Value);
            writer.Write(record.SeenTick);
            writer.Write(record.Position.X);
            writer.Write(record.Position.Y);
            writer.Write(record.Position.Z);
            writer.Write(record.InvestigationIssued);
            writer.Write(record.WarningIssued);
            writer.Write(record.InspectionStartedTick);
            writer.Write(record.InspectionCompleted);
            writer.Write(record.WarningCount);
            writer.Write(record.SightLostAfterWarning);
            writer.Write(record.AttackIssued);
        }
    }

    public void Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (reader.ReadInt32() != SaveMagic)
            throw new InvalidDataException("Stealth Rebalanced last-known-position data has an invalid header.");
        int version = reader.ReadInt32();
        if (version is < 2 or > SaveVersion)
            throw new InvalidDataException($"Stealth Rebalanced last-known-position format {version} is not supported.");
        int count = reader.ReadInt32();
        if (count is < 0 or > Capacity)
            throw new InvalidDataException($"Stealth Rebalanced last-known-position count {count} is outside the supported range.");

        var restored = new List<LastKnownPositionRecord>(count);
        for (int i = 0; i < count; i++)
        {
            var observer = new LastingId(reader.ReadUInt64());
            var target = new LastingId(reader.ReadUInt64());
            long seenTick = reader.ReadInt64();
            var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            bool investigationIssued = reader.ReadBoolean();
            bool warningIssued = reader.ReadBoolean();
            long inspectionStartedTick = version >= 3 ? reader.ReadInt64() : -1;
            bool inspectionCompleted = version >= 3 && reader.ReadBoolean();
            int warningCount = version >= 4 ? reader.ReadInt32() : (warningIssued ? 1 : 0);
            bool sightLostAfterWarning = version >= 4 && reader.ReadBoolean();
            bool attackIssued = version >= 5 && reader.ReadBoolean();
            var record = new LastKnownPositionRecord(
                observer, target, seenTick, position, investigationIssued, warningIssued,
                inspectionStartedTick, inspectionCompleted, warningCount, sightLostAfterWarning, attackIssued);
            if (record.Observer.IsNone || record.Target.IsNone || record.SeenTick < 0 || record.WarningCount is < 0 or > 3 ||
                !float.IsFinite(record.Position.X) || !float.IsFinite(record.Position.Y) || !float.IsFinite(record.Position.Z) ||
                restored.Exists(x => x.Observer == record.Observer && x.Target == record.Target))
                throw new InvalidDataException("Stealth Rebalanced last-known-position data contains an invalid record.");
            restored.Add(record);
        }

        _records.Clear();
        _records.AddRange(restored);
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_records.Count);
        foreach (var record in _records)
        {
            hasher.Add(record.Observer.Value);
            hasher.Add(record.Target.Value);
            hasher.Add((int)record.SeenTick);
            hasher.Add((int)(record.SeenTick >> 32));
            hasher.Add(record.Position.X);
            hasher.Add(record.Position.Y);
            hasher.Add(record.Position.Z);
            hasher.Add(record.InvestigationIssued);
            hasher.Add(record.WarningIssued);
            hasher.Add((int)record.InspectionStartedTick);
            hasher.Add((int)(record.InspectionStartedTick >> 32));
            hasher.Add(record.InspectionCompleted);
            hasher.Add(record.WarningCount);
            hasher.Add(record.SightLostAfterWarning);
            hasher.Add(record.AttackIssued);
        }
    }
}
