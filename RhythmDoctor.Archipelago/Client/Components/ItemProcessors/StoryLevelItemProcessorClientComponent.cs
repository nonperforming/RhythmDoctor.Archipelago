namespace RhythmDoctor.Archipelago.Client.Components.ItemProcessors;

internal class StoryLevelItemProcessorClientComponent : ItemProcessorClientComponent
{
  public override async Task Enable(StoryClient client, ArchipelagoSession session)
  {
    await base.Enable(client, session);
    LogTo.Information($"[{nameof(StoryLevelItemProcessorClientComponent)}] Enabled");
    // TODO: CACHE
    // throw new NotImplementedException();
  }

  internal override bool HandleItemInitial(ItemInfo itemInfo)
  {
    if (!Bindings.ItemIdToLevel.TryGetValue(itemInfo.ItemId, out Level level))
      return false; // Not a level.

    // Try to find if this level was cleared beforehand.
    if (!Bindings.LevelToStage.TryGetValue(level, out BaseStage? stage) && level != Level.RhythmWeightlifter)
    {
      LogTo.Warning(
        $"Level {level} was found but couldn't find related Stage."
          + " Ignoring any prior progress; setting rank to Rank.NotFinished"
      );
      Persistence.SetLevelRank(level, Rank.NotFinished);
      return true;
    }

    // Normal level
    SetLevelBestRank(level, stage);
    LogTo.Information("Handled level initial");
    return true;
  }

  internal override bool HandleItem(ItemInfo itemInfo)
  {
    if (!Bindings.ItemIdToLevel.TryGetValue(itemInfo.ItemId, out Level level))
      return false; // Not a level.

    LogTo.Information($"Handling standard level {level}");

    Persistence.SetLevelRank(level, Rank.NotFinished);
    return true;
  }

  // TODO: this.. probably shouldn't be in here?
  //       it's just here so UnlockItemPatch can use it for boss levels
  // TODO: could be optimized heavily, prevent iterating over ALL locations sent many many times.
  //       When Enabled, get the top rank for each level and cache it.
  //       Then retrieve it here.
  internal void SetLevelBestRank(Level level, BaseStage? stage = null)
  {
    if (level == Level.RhythmWeightlifter)
    {
      LogTo.Information("Handling Rhythm Weightlifter");
      // TODO: set level rank for each of the 12 stages to cleared
      //   Plugin.Logger.LogInfo($"[{nameof(StoryLevelItemProcessorClientComponent)}] Handling Rhythm Weightlifter");

      // As higher stage IDs are ordered highest (sequentially for 1-10, then 11-12 which was added later on),
      // and we don't have any specific Rank locations, we can take a shortcut and just set the last level unlocked
      // to the last Weightlifter location sent.
      // Note we can't simply pick the highest location because of other players potentially running !collect, which
      // has the potential to skip over levels.
      IEnumerable<int> weightlifterClearedStages = _session
        .Locations.AllLocationsChecked.Where(id => Bindings.RhythmWeightlifterStageToLocationID.Contains(id))
        .Select(id => Bindings.RhythmWeightlifterStageToLocationID.IndexOf(id) + 1);

      int lastClearedStage = 0;
      foreach (int clearedStage in weightlifterClearedStages)
      {
        if (lastClearedStage + 1 == clearedStage)
        {
          lastClearedStage++;
          continue;
        }

        LogTo.Information($"Next cleared stage is non-consecutive: {lastClearedStage} to {clearedStage}");
        break;
      }

      LogTo.Information($"Setting Weightlifter cleared up to {lastClearedStage}");
      Persistence.SetRhythmWeightlifterLastLevelUnlocked(lastClearedStage);
      return;
    }

    if (stage is null)
    {
      LogTo.Error($"Can't clear past {level} locations with null stage");
      return;
    }

    LogTo.Information("Handling standard level");
    (Rank, long)[] stageLocationIds;

    switch (stage)
    {
      case RegularStage regularStage:
        stageLocationIds =
        [
          (Rank.S, regularStage.SRankLocation),
          (Rank.A, regularStage.ARankLocation),
          (Rank.B, regularStage.BRankLocation),
        ];
        break;
      case BossStage bossStage:
        stageLocationIds = bossStage.CompletePlusLocation.HasValue
          ?
          [
            (Rank.BossPerfect, bossStage.PerfectLocation),
            (Rank.BossNoCheckpoints, bossStage.CompletePlusLocation.Value),
            (Rank.BossClear, bossStage.ClearLocation),
          ]
          : [(Rank.BossPerfect, bossStage.PerfectLocation), (Rank.BossClear, bossStage.ClearLocation)];
        break;
      default:
        throw new InvalidOperationException("Can't get best rank for this type of Stage.");
    }

    // ReSharper disable once NullableWarningSuppressionIsUsed
    ReadOnlyCollection<long> locations = Plugin.StoryClient.Session!.Locations.AllLocationsChecked;

    // Locations are always sent in the order of B-A-S ranks, so if we iterate in reverse we always
    //  will catch the highest rank first.
    for (int sentLocationsIndex = locations.Count - 1; sentLocationsIndex >= 0; sentLocationsIndex--)
    {
      long locationId = locations[sentLocationsIndex];

      foreach ((Rank rank, long stageLocationId) in stageLocationIds)
      {
        if (stageLocationId == locationId)
          Persistence.SetLevelRank(level, rank);
      }
    }
    Persistence.SetLevelRank(level, Rank.NotFinished);
  }
}
