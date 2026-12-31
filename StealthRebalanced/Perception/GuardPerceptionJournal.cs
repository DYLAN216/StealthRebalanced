using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Meitou.Simulation;
using Meitou.Simulation.Player;

namespace StealthRebalanced.Perception;

/// <summary>
/// A recent, bounded snapshot of Meitou's native stealth exposure for one observer-target pair.
/// CharacterId is deliberately not stored: both references are stable LastingIds.
/// </summary>
public readonly record struct GuardPerceptionRecord(
    LastingId Observer,
    LastingId Target,
    long ObservationTick,
    StealthExposure Exposure,
    int ObserverFaction,
    int TargetFaction,
    bool HasSenseEntry,
    bool SenseFaded,
    bool Seen,
    bool Heard,
    bool SpotMeterFull,
    long SenseTick,
    Vector3 SensePlace);

/// <summary>
/// Keeps the latest native exposure snapshot for each observed pair. This is evidence storage, not a guard
/// classifier: the observer may be a hostile NPC that is not a shop guard, and Detected may also be produced
/// by Meitou's forced Notice path.
/// </summary>
public sealed class GuardPerceptionJournal
{
    public const int Capacity = 256;

    private const int SaveMagic = 0x53525047; // "GPRS"
    private const int SaveVersion = 1;

    private readonly List<GuardPerceptionRecord> _records = new(Capacity);

    public int Count => _records.Count;

    public IReadOnlyList<GuardPerceptionRecord> Records => _records;

    public GuardPerceptionRecord this[int index] => _records[index];

    /// <summary>
    /// Updates a pair only with an observation at least as recent as the stored one.
    /// </summary>
    public bool Observe(in GuardPerceptionRecord record)
    {
        Validate(record);

        int existing = Find(record.Observer, record.Target);
        if (existing >= 0)
        {
            if (_records[existing].ObservationTick > record.ObservationTick)
                return false;

            _records.RemoveAt(existing);
        }
        else if (_records.Count == Capacity)
        {
            _records.RemoveAt(0);
        }

        _records.Add(record);
        return true;
    }

    public bool TryGet(LastingId observer, LastingId target, out GuardPerceptionRecord record)
    {
        int index = Find(observer, target);
        if (index < 0)
        {
            record = default;
            return false;
        }

        record = _records[index];
        return true;
    }

    /// <summary>
    /// Removes snapshots older than the native watcher window. The game may leave stale entries in the
    /// Watchers list until another notice arrives, so the adapter also applies this check while reading.
    /// </summary>
    public void Expire(long currentTick, long maxAgeTicks)
    {
        for (int i = _records.Count - 1; i >= 0; i--)
        {
            if (!IsWithinWindow(currentTick, _records[i].ObservationTick, maxAgeTicks))
                _records.RemoveAt(i);
        }
    }

    public static bool IsWithinWindow(long currentTick, long observationTick, long maxAgeTicks)
    {
        if (maxAgeTicks < 0 || currentTick < observationTick || observationTick < 0)
            return false;

        return currentTick - observationTick <= maxAgeTicks;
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
            writer.Write(record.ObservationTick);
            writer.Write((byte)record.Exposure);
            writer.Write(record.ObserverFaction);
            writer.Write(record.TargetFaction);
            writer.Write(record.HasSenseEntry);
            writer.Write(record.SenseFaded);
            writer.Write(record.Seen);
            writer.Write(record.Heard);
            writer.Write(record.SpotMeterFull);
            writer.Write(record.SenseTick);
            writer.Write(record.SensePlace.X);
            writer.Write(record.SensePlace.Y);
            writer.Write(record.SensePlace.Z);
        }
    }

    public void Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        int magic = reader.ReadInt32();
        if (magic != SaveMagic)
            throw new InvalidDataException("Stealth Rebalanced perception data has an invalid header.");

        int version = reader.ReadInt32();
        if (version != SaveVersion)
            throw new InvalidDataException($"Stealth Rebalanced perception format {version} is not supported.");

        int count = reader.ReadInt32();
        if (count is < 0 or > Capacity)
            throw new InvalidDataException($"Stealth Rebalanced perception count {count} is outside the supported range.");

        var restored = new List<GuardPerceptionRecord>(count);
        for (int i = 0; i < count; i++)
        {
            var record = new GuardPerceptionRecord(
                Observer: new LastingId(reader.ReadUInt64()),
                Target: new LastingId(reader.ReadUInt64()),
                ObservationTick: reader.ReadInt64(),
                Exposure: (StealthExposure)reader.ReadByte(),
                ObserverFaction: reader.ReadInt32(),
                TargetFaction: reader.ReadInt32(),
                HasSenseEntry: reader.ReadBoolean(),
                SenseFaded: reader.ReadBoolean(),
                Seen: reader.ReadBoolean(),
                Heard: reader.ReadBoolean(),
                SpotMeterFull: reader.ReadBoolean(),
                SenseTick: reader.ReadInt64(),
                SensePlace: new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));

            ValidateReadRecord(record);
            if (restored.Exists(x => x.Observer == record.Observer && x.Target == record.Target))
                throw new InvalidDataException("Stealth Rebalanced perception data contains a duplicate observer-target pair.");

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
            AddLong(ref hasher, record.ObservationTick);
            hasher.Add((int)record.Exposure);
            hasher.Add(record.ObserverFaction);
            hasher.Add(record.TargetFaction);
            hasher.Add(record.HasSenseEntry);
            hasher.Add(record.SenseFaded);
            hasher.Add(record.Seen);
            hasher.Add(record.Heard);
            hasher.Add(record.SpotMeterFull);
            AddLong(ref hasher, record.SenseTick);
            hasher.Add(record.SensePlace.X);
            hasher.Add(record.SensePlace.Y);
            hasher.Add(record.SensePlace.Z);
        }
    }

    private int Find(LastingId observer, LastingId target) =>
        _records.FindIndex(x => x.Observer == observer && x.Target == target);

    private static void Validate(GuardPerceptionRecord record)
    {
        if (record.Observer.IsNone || record.Target.IsNone)
            throw new ArgumentException("A perception record requires stable observer and target IDs.", nameof(record));
        if (record.ObservationTick < 0)
            throw new ArgumentOutOfRangeException(nameof(record), "Observation ticks must be non-negative.");
        if (record.Exposure is not (StealthExposure.Noticed or StealthExposure.Detected))
            throw new ArgumentOutOfRangeException(nameof(record), "Only native Noticed and Detected watcher records are stored.");
        if (!float.IsFinite(record.SensePlace.X) || !float.IsFinite(record.SensePlace.Y) || !float.IsFinite(record.SensePlace.Z))
            throw new ArgumentOutOfRangeException(nameof(record), "The sensed position must contain finite coordinates.");
    }

    private static void ValidateReadRecord(GuardPerceptionRecord record)
    {
        try
        {
            Validate(record);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Stealth Rebalanced perception data contains an invalid record.", ex);
        }
    }

    private static void AddLong(ref StateHasher hasher, long value)
    {
        hasher.Add((int)value);
        hasher.Add((int)(value >> 32));
    }
}
