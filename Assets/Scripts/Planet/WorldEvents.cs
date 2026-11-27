using System;

public readonly struct WorldCreatedEvent
{
    public readonly WorldState World;

    public WorldCreatedEvent(WorldState world)
    {
        World = world;
    }
}

public readonly struct WorldStatsChangedEvent
{
    public readonly string WorldId;
    public readonly string StatId;
    public readonly float PreviousValue;
    public readonly float NewValue;

    public WorldStatsChangedEvent(string worldId, string statId, float previousValue, float newValue)
    {
        WorldId = worldId;
        StatId = statId;
        PreviousValue = previousValue;
        NewValue = newValue;
    }
}

public static class WorldEvents
{
    public static event Action<WorldCreatedEvent> OnWorldCreated;
    public static event Action<WorldStatsChangedEvent> OnWorldStatsChanged;

    public static void PublishWorldCreated(WorldState world)
    {
        OnWorldCreated?.Invoke(new WorldCreatedEvent(world));
    }

    public static void PublishWorldStatsChanged(string worldId, string statId, float previousValue, float newValue)
    {
        OnWorldStatsChanged?.Invoke(new WorldStatsChangedEvent(worldId, statId, previousValue, newValue));
    }
}