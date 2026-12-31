using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Meitou.Simulation;

namespace StealthRebalanced.Perception;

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
    bool AttackIssued = false,
    long NextTransitionTick = -1,
    long SearchStartedTick = -1,
    long SearchDeadlineTick = -1,
    bool StealthPaused = false,\n    long PauseStartedTick = -1);

/// <summary>
/// Bounded durable state for one observer/target response. Visual position is updated only by
/// confirmed native visual sense; warning timers and search windows survive saves.
/// </summary>
public sealed class LastKnownPositionJournal
{
    public const int Capacity = 256;
    private const int SaveMagic = 0x53524C50;
    private const int SaveVersion = 7;
    private readonly List<LastKnownPositionRecord> _records = new(Capacity);

    public int Count => _records.Count;
    public IReadOnlyList<LastKnownPositionRecord> Records => _records;

    public bool ObserveVisual(LastingId observer, LastingId target, long tick, Vector3 position, bool seen)
    {
        if (!seen || observer.IsNone || target.IsNone || tick < 0 ||
            !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            return false;

        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index >= 0)
        {
            var previous = _records[index];
            if (previous.SeenTick > tick) return false;
            _records[index] = previous with
            {
                SeenTick = tick,
                Position = position,
                InvestigationIssued = false,
                InspectionStartedTick = -1,
                InspectionCompleted = false,
                SearchStartedTick = -1,
                SearchDeadlineTick = -1,
                SightLostAfterWarning = false
            };
            return true;
        }

        if (_records.Count == Capacity) _records.RemoveAt(0);
        _records.Add(new(observer, target, tick, position));
        return true;
    }

    public bool TryGet(LastingId observer, LastingId target, out LastKnownPositionRecord record)
    {
        int index = _records.FindIndex(x => x.Observer == observer && x.Target == target);
        if (index < 0) { record = default; return false; }
        record = _records[index];
        return true;
    }

    public bool TryMarkInvestigationIssued(LastingId observer, LastingId target)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].InvestigationIssued) return false;
        _records[i] = _records[i] with { InvestigationIssued = true };
        return true;
    }

    public bool TryStartInspection(LastingId observer, LastingId target, long tick)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].InspectionStartedTick >= 0 || tick < 0) return false;
        _records[i] = _records[i] with { InspectionStartedTick = tick };
        return true;
    }

    public bool TryCompleteInspection(LastingId observer, LastingId target)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].InspectionStartedTick < 0 || _records[i].InspectionCompleted) return false;
        _records[i] = _records[i] with { InspectionCompleted = true };
        return true;
    }

    public bool TryGetWarningCount(LastingId observer, LastingId target, out int count)
    {
        int i = Find(observer, target);
        count = i >= 0 ? _records[i].WarningCount : 0;
        return i >= 0;
    }

    public bool TryMarkWarningIssued(LastingId observer, LastingId target) =>
        TryMarkWarningIssued(observer, target, -1);

    public bool TryMarkWarningIssued(LastingId observer, LastingId target, long nextTransitionTick)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].WarningCount >= 3 || _records[i].AttackIssued) return false;
        var r = _records[i];
        _records[i] = r with
        {
            WarningIssued = true,
            WarningCount = r.WarningCount + 1,
            SightLostAfterWarning = false,
            NextTransitionTick = nextTransitionTick,
            StealthPaused = false
        };
        return true;
    }

    public bool TryMarkAttackIssued(LastingId observer, LastingId target)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].AttackIssued || _records[i].WarningCount != 3) return false;
        _records[i] = _records[i] with { AttackIssued = true, NextTransitionTick = -1 };
        return true;
    }

    public bool TryMarkSightLost(LastingId observer, LastingId target)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].WarningCount == 0 || _records[i].SightLostAfterWarning) return false;
        _records[i] = _records[i] with { SightLostAfterWarning = true };
        return true;
    }

    public bool TryPause(LastingId observer, LastingId target, long tick = -1)
    {
        int i = Find(observer, target);
        if (i < 0 || _records[i].StealthPaused || _records[i].AttackIssued) return false;
        _records[i] = _records[i] with { StealthPaused = true, PauseStartedTick = tick };
        return true;
    }

    public bool TryResume(LastingId observer, LastingId target, long tick)
    {
        int i = Find(observer, target);
        if (i < 0 || !_records[i].StealthPaused || tick < 0) return false;
        var r = _records[i];
        long remaining = r.NextTransitionTick < 0 || r.PauseStartedTick < 0
            ? 0
            : Math.Max(0, r.NextTransitionTick - r.PauseStartedTick);
        _records[i] = r with { StealthPaused = false, NextTransitionTick = tick + remaining, PauseStartedTick = -1 };
        return true;
    }

    public bool TrySetSearchWindow(LastingId observer, LastingId target, long startedTick, long deadlineTick)
    {
        int i = Find(observer, target);
        if (i < 0 || startedTick < 0 || deadlineTick < startedTick || _records[i].SearchStartedTick >= 0) return false;
        _records[i] = _records[i] with { SearchStartedTick = startedTick, SearchDeadlineTick = deadlineTick };
        return true;
    }

    public bool TryAbandon(LastingId observer, LastingId target)
    {
        int i = Find(observer, target);
        if (i < 0) return false;
        _records.RemoveAt(i);
        return true;
    }

    private int Find(LastingId observer, LastingId target) =>
        _records.FindIndex(x => x.Observer == observer && x.Target == target);

    public void Write(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var w = new BinaryWriter(stream, Encoding.UTF8, true);
        w.Write(SaveMagic); w.Write(SaveVersion); w.Write(_records.Count);
        foreach (var r in _records)
        {
            w.Write(r.Observer.Value); w.Write(r.Target.Value); w.Write(r.SeenTick);
            w.Write(r.Position.X); w.Write(r.Position.Y); w.Write(r.Position.Z);
            w.Write(r.InvestigationIssued); w.Write(r.WarningIssued); w.Write(r.InspectionStartedTick);
            w.Write(r.InspectionCompleted); w.Write(r.WarningCount); w.Write(r.SightLostAfterWarning);
            w.Write(r.AttackIssued); w.Write(r.NextTransitionTick); w.Write(r.SearchStartedTick);
            w.Write(r.SearchDeadlineTick); w.Write(r.StealthPaused); w.Write(r.PauseStartedTick);
        }
    }

    public void Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var r = new BinaryReader(stream, Encoding.UTF8, true);
        if (r.ReadInt32() != SaveMagic) throw new InvalidDataException("Stealth Rebalanced last-known-position data has an invalid header.");
        int version = r.ReadInt32();
        if (version is < 2 or > SaveVersion) throw new InvalidDataException($"Stealth Rebalanced last-known-position format {version} is not supported.");
        int count = r.ReadInt32();
        if (count is < 0 or > Capacity) throw new InvalidDataException($"Stealth Rebalanced last-known-position count {count} is outside the supported range.");
        var restored = new List<LastKnownPositionRecord>(count);
        for (int n = 0; n < count; n++)
        {
            var observer = new LastingId(r.ReadUInt64()); var target = new LastingId(r.ReadUInt64());
            long seenTick = r.ReadInt64(); var position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            bool investigation = r.ReadBoolean(); bool warning = r.ReadBoolean();
            long inspectionTick = version >= 3 ? r.ReadInt64() : -1;
            bool inspectionDone = version >= 3 && r.ReadBoolean();
            int warningCount = version >= 4 ? r.ReadInt32() : (warning ? 1 : 0);
            bool sightLost = version >= 4 && r.ReadBoolean();
            bool attack = version >= 5 && r.ReadBoolean();
            long nextTransition = version >= 6 ? r.ReadInt64() : -1;
            long searchStart = version >= 6 ? r.ReadInt64() : -1;
            long searchDeadline = version >= 6 ? r.ReadInt64() : -1;
            bool paused = version >= 6 && r.ReadBoolean();\n            long pauseStarted = version >= 7 ? r.ReadInt64() : -1;
            var item = new LastKnownPositionRecord(observer, target, seenTick, position, investigation, warning,
                inspectionTick, inspectionDone, warningCount, sightLost, attack, nextTransition, searchStart, searchDeadline, paused, pauseStarted);
            if (observer.IsNone || target.IsNone || seenTick < 0 || warningCount is < 0 or > 3 ||
                !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
                restored.Exists(x => x.Observer == observer && x.Target == target))
                throw new InvalidDataException("Stealth Rebalanced last-known-position data contains an invalid record.");
            restored.Add(item);
        }
        _records.Clear(); _records.AddRange(restored);
    }

    public void Hash(ref StateHasher h)
    {
        h.Add(_records.Count);
        foreach (var r in _records)
        {
            h.Add(r.Observer.Value); h.Add(r.Target.Value);
            h.Add((int)r.SeenTick); h.Add((int)(r.SeenTick >> 32));
            h.Add(r.Position.X); h.Add(r.Position.Y); h.Add(r.Position.Z);
            h.Add(r.InvestigationIssued); h.Add(r.WarningIssued);
            h.Add((int)r.InspectionStartedTick); h.Add((int)(r.InspectionStartedTick >> 32));
            h.Add(r.InspectionCompleted); h.Add(r.WarningCount); h.Add(r.SightLostAfterWarning); h.Add(r.AttackIssued);
            h.Add((int)r.NextTransitionTick); h.Add((int)(r.NextTransitionTick >> 32));
            h.Add((int)r.SearchStartedTick); h.Add((int)(r.SearchStartedTick >> 32));
            h.Add((int)r.SearchDeadlineTick); h.Add((int)(r.SearchDeadlineTick >> 32)); h.Add(r.StealthPaused);\n            h.Add((int)r.PauseStartedTick); h.Add((int)(r.PauseStartedTick >> 32));
        }
    }
}
