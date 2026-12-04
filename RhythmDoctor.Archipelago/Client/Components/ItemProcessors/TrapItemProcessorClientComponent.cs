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

    Plugin.Logger.LogInfo($"[{nameof(TrapItemProcessorClientComponent)}] Enabling...");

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

      Plugin.Logger.LogInfo($"[{nameof(TrapItemProcessorClientComponent)}] Remote {trapUid} = {remote}");
      _remoteTrapClearCache[trapUid] = remote;
    }

    Plugin.Logger.LogInfo($"[{nameof(TrapItemProcessorClientComponent)}] Enabled");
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
      Plugin.Logger.LogDebug(
        $"[{nameof(TrapItemProcessorClientComponent)}] Trap {trapUid} already cleared, skipping (l<r: {local}<{remote})"
      );
      return true;
    }

    // Not cleared already, add to modifier manager
    Plugin.Logger.LogInfo(
      $"[{nameof(TrapItemProcessorClientComponent)}] Trap {trapUid} not cleared previously, handling normally (l>r: {local}>{remote} is false, OR r==0)"
    );
    return HandleItem(itemInfo);
  }

  internal override bool HandleItem(ItemInfo itemInfo)
  {
    if (!Bindings.ModifierItemIdToModifierUid.TryGetValue(itemInfo.ItemId, out string trapUid))
      return false; // Not a trap

    Plugin.Logger.LogInfo($"[{nameof(TrapItemProcessorClientComponent)}] Handling trap {trapUid} normally");

    _client.ModifierManagerComponent!.AddModifierToQueue(trapUid);
    return true;
  }

  internal async Task UpdateRemoteModifierClears(IEnumerable<IModifier> modsToUpdate)
  {
#if DEBUG
    try
    {
#endif
      if (!modsToUpdate.Any())
      {
        Plugin.Logger.LogError(
          $"[{nameof(ArchipelagoModifierManagerClientComponent)}] Mods to update is empty! If no modifiers was set, this is OK, otherwise this scenario should not be possible! Cleared trap remote status will not update..."
        );
      }

      Plugin.Logger.LogInfo(
        $"[{nameof(ArchipelagoModifierManagerClientComponent)}] Updating remote modifier clears..."
      );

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
        Plugin.Logger.LogInfo(
          $"[{nameof(ArchipelagoModifierManagerClientComponent)}] ({mod.Uid}) Getting remote clear status..."
        );
        uint remote = await Plugin.StoryClient.Session!.DataStorage[Scope.Slot, mod.Uid].GetAsync<uint>();
        uint local = _localTrapClearCache[mod.Uid];

        // Somebody else has already cleared this, do not update remotely.
        if (remote > local)
        {
          Plugin.Logger.LogWarning(
            $"[{nameof(ArchipelagoModifierManagerClientComponent)}] ({mod.Uid}) Remote is larger than local ({remote}>{local}). This should only happen if somebody else is connected on this slot and has already cleared the mod!"
          );
          _localTrapClearCache[mod.Uid]++;
          return;
        }

        // Expected case, remote==local, just +1 to the remote.
        uint updated = _localTrapClearCache[mod.Uid]++;
        Plugin.StoryClient.Session!.DataStorage[Scope.Slot, mod.Uid]++;
        Plugin.Logger.LogInfo(
          $"[{nameof(ArchipelagoModifierManagerClientComponent)}] ({mod.Uid}) Added 1 to remote clear, it is now {updated}! (Old remote: {remote}, local: {local})"
        );
      }
#if DEBUG
    }
    catch (Exception e)
    {
      Plugin.Logger.LogError(e.ToString());
    }
#endif
  }
}
