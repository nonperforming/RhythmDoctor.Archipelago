namespace RhythmDoctor.Archipelago.Client.Components.ItemProcessors;

internal class TrapItemProcessorClientComponent : ItemProcessorClientComponent
{
  // so DebugMenu can look inside of it
#if DEBUG
  internal Dictionary<string, uint> _localTrapClearCache = new();
  internal Dictionary<string, uint> _remoteTrapClearCache = new();
#else
  private Dictionary<string, uint> _localTrapClearCache = new();
  private Dictionary<string, uint> _remoteTrapClearCache = new();
#endif

  public override async Task Enable(StoryClient client, ArchipelagoSession session)
  {
    await base.Enable(client, session);

    LogTo.Information("Enabling...");

    // TODO: do in parallel
    // Get remote trap cache
    foreach (string trapUid in ModifierRegistry.GetAllRegisteredTrapsUid())
    {
      _localTrapClearCache[trapUid] = 0;
      uint remote = 0;
      await Plugin.StoryClient.Session!.DataStorage.InitializeAsync<uint>(
        trapUid,
        (fetched) => remote = fetched,
        () =>
        {
          session.DataStorage[Scope.Slot, trapUid] = 0;
          return 0;
        }
      );

      LogTo.Information($"Remote {trapUid} = {remote}");
      _remoteTrapClearCache[trapUid] = remote;
    }

    LogTo.Information("Enabled");
  }

  internal override bool HandleItemInitial(ItemInfo itemInfo)
  {
    if (!Bindings.ModifierItemIdToModifierUid.TryGetValue(itemInfo.ItemId, out string trapUid))
      return false; // Not a trap

    // Do not add already cleared traps
    uint local = _localTrapClearCache[trapUid]++; // local skipped traps
    uint remote = _remoteTrapClearCache[trapUid]; // max cleared traps in DataStorage

    if (local < remote && remote != 0)
    {
      LogTo.Debug($"Trap {trapUid} already cleared, skipping (l<r: {local}<{remote})");
      return true;
    }

    // Not cleared already, add to modifier manager
    LogTo.Information(
      $"Trap {trapUid} not cleared previously, handling normally (l>r: {local}>{remote} is false, OR r==0)"
    );
    return HandleItem(itemInfo);
  }

  internal override bool HandleItem(ItemInfo itemInfo)
  {
    if (!Bindings.ModifierItemIdToModifierUid.TryGetValue(itemInfo.ItemId, out string trapUid))
      return false; // Not a trap

    LogTo.Information($"Handling trap {trapUid} normally");

    _client.ModifierManagerComponent!.AddModifierToQueue(trapUid);
    return true;
  }

#if DEBUG
  // [LogToErrorOnException]
  //   Fody: Could not log exceptions for ... async methods are not currently supported. Feel free to submit a pull request if you want this feature.
#endif
  internal async Task UpdateRemoteModifierClears(IEnumerable<IModifier> modsToUpdate)
  {
#if DEBUG
    try
    {
#endif
      if (!modsToUpdate.Any())
      {
        LogTo.Error(
          "Mods to update is empty! If no modifiers was set, this is OK, otherwise this scenario should not be possible! Cleared trap remote status will not update..."
        );
      }

      LogTo.Information("Updating remote modifier clears...");

      // TODO: Err, can these fail?
      //       Is it OK to possibly bombard the AP server with a bunch of these at once?
      //       Do I need to add a ratelimit?
      //       Last time I did something like this the AP server would silently drop the updates.
      foreach (IModifier mod in modsToUpdate)
      {
        // We can't simply just ++ to the data storage:
        // if multiple clients are connected to the same slot simultaneously,
        // both clients can add a clear for what would otherwise be the same mod (item)
        // (which will cause bugs on reconnect).
        LogTo.Information($"{mod.Uid}: Getting remote clear status...");
        uint remote = await Plugin.StoryClient.Session!.DataStorage[Scope.Slot, mod.Uid].GetAsync<uint>();
        uint local = _localTrapClearCache[mod.Uid];

        // Somebody else has already cleared this, do not update remotely.
        if (remote > local)
        {
          LogTo.Warning(
            $"{mod.Uid}: Remote is larger than local ({remote}>{local}). This should only happen if somebody else is connected on this slot and has already cleared the mod!"
          );
          _localTrapClearCache[mod.Uid]++;
          return;
        }

        // Expected case, remote==local, just +1 to the remote.
        uint updated = _localTrapClearCache[mod.Uid]++;
        Plugin.StoryClient.Session!.DataStorage[Scope.Slot, mod.Uid]++;
        LogTo.Information(
          $"{mod.Uid}: Added 1 to remote clear, it is now {updated}! (Old remote: {remote}, local: {local})"
        );
      }
#if DEBUG
    }
    catch (Exception e)
    {
      LogTo.Error(e.ToString());
    }
#endif
  }
}
