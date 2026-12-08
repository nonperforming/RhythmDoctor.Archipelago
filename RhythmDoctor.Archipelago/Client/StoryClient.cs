using Archipelago.MultiClient.Net.Packets;

namespace RhythmDoctor.Archipelago.Client;

/// <summary>
/// Archipelago client for the story mode.
/// </summary>
internal sealed class StoryClient : IDisposable
{
  // Login information
  internal LoginInformation LoginInformation { get; private set; }

  // Components
  internal ItemProcessorClientComponent[] ItemProcessorComponents { get; private set; } = null!;
  internal TrapItemProcessorClientComponent TrapItemProcessorComponent { get; private set; } = null!;

  internal ArchipelagoModifierManagerClientComponent? ModifierManagerComponent { get; private set; }
  internal DeathLinkClientComponent? DeathLinkComponent { get; private set; }
  internal ReplicationClientComponent? ReplicationComponent { get; private set; }

  // State
  internal ClientState State { get; private set; } = ClientState.NotReady;
  internal StorySlotData Slot { get; private set; }

  /// <summary>
  /// Patches that are applied after logging into Archipelago, and unapplied after logging out.
  /// </summary>
  private static readonly Type[] PostLoginPatches =
  [
    typeof(Act5Patch),
    typeof(ClearStoryLocationPatch),
    typeof(DeathLinkPatch),
    //typeof(JanitorPatch), // use pause menu for in/outbox
    typeof(LevelSelectVisualFixesPatch),
    typeof(RhythmDogtorLevelPatch),
    typeof(RhythmWeightlifterPatch),
    typeof(RunningCharactersPatch),
    typeof(SkipCutscenePatch),
    typeof(SkipTutorialPatch),
    typeof(UnlockItemPatch),
    typeof(WelcomeBackPatch),
    typeof(SavingPatch),
    typeof(UnapplyPatchesPatch),
  ];

  internal IEnumerable<IClientComponent> ClientComponents
  {
    get
    {
      foreach (ItemProcessorClientComponent itemProcessorComponent in ItemProcessorComponents)
        yield return itemProcessorComponent;
      if (ModifierManagerComponent is not null)
        yield return ModifierManagerComponent;
      if (DeathLinkComponent is not null)
        yield return DeathLinkComponent;
      if (ReplicationComponent is not null)
        yield return ReplicationComponent;
    }
  }

  internal ArchipelagoSession? Session { get; private set; }

#if DEBUG
  internal int _lastReceivedItemIndex;
#else
  private int _lastReceivedItemIndex;
#endif
  private readonly CancellationTokenSource _cancellationTokenSource = new();

  internal StoryClient(LoginInformation loginInformation)
  {
    LoginInformation = loginInformation;
  }

  internal ArchipelagoSession CreateSession()
  {
    void BindEvents(ArchipelagoSession session)
    {
      session.Socket.ErrorReceived += (
        (__exception, __message) =>
        {
          if (State is ClientState.Recovering or ClientState.Disconnected)
            return;

          Plugin.Logger.LogFatal($"[{nameof(StoryClient)}] Socket error {__exception} - {__message}");
          // Must assume this is fatal: we can get a WebSocketException like 'The remote party closed the WebSocket connection without completing the close handshake.'
          State = ClientState.Disconnected;
          _ = Reconnect();
        }
      );
      // TODO: attempt reconnect on socket close.
      //       Remember to process items we may have received from time of disconnection to reconnection
      session.Socket.SocketClosed += (
        __reason =>
        {
          if (State is ClientState.Recovering or ClientState.Disconnected)
            return;

          Plugin.Logger.LogFatal($"[{nameof(StoryClient)}] Archipelago client closed ({__reason}), disposing...");
          State = ClientState.Disconnected;
          _ = Reconnect();
        }
      );
      session.MessageLog.OnMessageReceived += (
        __message => Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Received message \"{__message}\"")
      );
      session.Items.ItemReceived += (helper) =>
      {
        if (State == ClientState.Ready)
        {
          ItemInfo item = helper.DequeueItem();
          Plugin.Logger.LogDebug($"[{nameof(StoryClient)}] Received item {item.ItemName} ({item.ItemId})...");
          HandleItem(item);
        }
        else
        {
          Plugin.Logger.LogDebug($"[{nameof(StoryClient)}] Not ready to handle items yet...");
        }
      };
    }

    ThrowIfNotReadyFor(ClientState.CreatingSession);
    State = ClientState.CreatingSession;
    Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Creating Archipelago session to {LoginInformation.Uri}");

    Session = ArchipelagoSessionFactory.CreateSession(LoginInformation.Uri);
    BindEvents(Session);
    State = ClientState.CreatedSession;

    return Session;
  }

  /// <summary>
  /// Log into the Archipelago server with the <see cref="LoginInformation"/>
  /// given via <see cref="StoryClient"/>'s constructor.
  /// </summary>
  /// <remarks>
  /// <see cref="CreateSession"/> should be called prior to calling this.
  /// </remarks>
  internal async Task<LoginResult> Login()
  {
    // TODO: break into multiple methods, don't login and go to level select here
    ThrowIfNotReadyFor(ClientState.LoggingIn);

    // At this point Session is guaranteed to not be null

    State = ClientState.LoggingIn;
    Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Connecting...");
    // ReSharper disable once NullableWarningSuppressionIsUsed
    RoomInfoPacket roomInfo = await Session!.ConnectAsync();
    Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Logging in...");
    // ReSharper disable once NullableWarningSuppressionIsUsed
    LoginResult loginResult = await Session!.LoginAsync(
      Bindings.GAME,
      LoginInformation.SlotName,
      ItemsHandlingFlags.AllItems,
      new Version(0, 6, 7),
      password: LoginInformation.Password
    );

    if (loginResult is not LoginSuccessful loginSuccessful)
    {
      // TODO: handle failure gracefully
      return loginResult as LoginFailure
        ?? throw new InvalidOperationException("Login not successful but not failure either!?");
    }
    Slot = new StorySlotData(loginSuccessful.SlotData);

    ReplicationComponent = new StoryReplicationClientComponent();

    // Create DeathLink if applicable
    Configuration.DeathLinkConfig deathLinkConfig = await Configuration.GetDeathLink();
    if (
      deathLinkConfig == Configuration.DeathLinkConfig.On
      || (deathLinkConfig == Configuration.DeathLinkConfig.FollowSlot && Slot.deathLink)
    )
    {
      DeathLinkComponent = new DeathLinkClientComponent();
    }

    TrapItemProcessorComponent = new TrapItemProcessorClientComponent();
    ItemProcessorComponents = [new StoryLevelItemProcessorClientComponent(), TrapItemProcessorComponent];
    ModifierManagerComponent = new ArchipelagoModifierManagerClientComponent();

    // If we got here then SavingPatch has been applied, and this should be safe.
    Persistence.slotPrefs[Configuration.GetSlotToUse()].dict.Clear();

    // Apply necessary patches.
    Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Applying post-login patches");
    PatchHelper.ApplyPatches(PatchHelper.PATCH_ID_POST_LOGIN, PostLoginPatches);
    PatchHelper.ApplyPatches(PatchHelper.PATCH_ID_SLEEVE_PAINT, typeof(LockSleevePaintPatch));

    // Wait for all components to enable.
    await Task.WhenAll(ClientComponents.Select(__component => __component.Enable(this, Session)).ToArray());

    // Let LockSleevePaintPatch set the Sleeve Paint to a default colour
    Persistence.p1Skin.Reload();
    Persistence.p2Skin.Reload();

    // Some levels come unlocked by default, such as X-1.
    // Lock all levels to force the user to unlock them with an item.
    foreach (Level level in Enum.GetValues(typeof(Level)))
    {
      Persistence.SetLevelRank(level, Rank.NotAvailable, true);
    }

    State = ClientState.LoggedIn;
    return loginResult;
  }

  /// <summary>
  /// Attempts to reconnect to the same lobby.
  /// </summary>
  /// <returns>Result of the last attempt to login.</returns>
  internal async Task<LoginResult> Reconnect(int tries = 0, int maxTries = -1)
  {
    ThrowIfNotReadyFor(ClientState.Recovering);
    State = ClientState.Recovering;

    if (tries != 0)
    {
      int delay = Configuration.GetAutoReconnectDelay();
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Waiting {delay}ms before retrying...");
      await Task.Delay(TimeSpan.FromMilliseconds(delay));
    }

    try
    {
      try
      {
        if (Session is not null)
          await Session.Socket.DisconnectAsync();
      }
      catch
      {
        // NRE @ System.Net.WebSockets.WebSocketHandle.CloseAsync
        // WebSocketException @ The WebSocket is in an invalid state ('Aborted') for this operation. Valid states are: 'Open, CloseReceived, CloseSent'
      }

      tries++;
      if (maxTries == -1)
        maxTries = Configuration.GetAutoReconnectMaxRetries();

      Plugin.Logger.LogWarning($"[{nameof(StoryClient)}] Attemping to reconnect (try {tries}/{maxTries})...");

      // TODO: do not duplicate
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Reconnecting...");
      // ReSharper disable once NullableWarningSuppressionIsUsed
      RoomInfoPacket roomInfo = await Session!.ConnectAsync();
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Reconnected to {roomInfo.SeedName}; logging in...");
      // ReSharper disable once NullableWarningSuppressionIsUsed
      LoginResult loginResult = await Session!.LoginAsync(
        Bindings.GAME,
        LoginInformation.SlotName,
        ItemsHandlingFlags.AllItems,
        new Version(0, 6, 7),
        password: LoginInformation.Password
      );

      if (loginResult is not LoginSuccessful)
      {
        if (tries >= maxTries)
        {
          Plugin.Logger.LogFatal($"[{nameof(StoryClient)}] Unable to reconnect, considering situation unsalvagable...");
          Plugin.ToExecuteOnMainThread.Enqueue(Dispose);
          return loginResult;
        }
        Plugin.Logger.LogWarning($"[{nameof(StoryClient)}] Login failed, retrying...");
        return await Reconnect(tries, maxTries);
      }

      // Success!
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Reconnect succeeded!");

      // Skip past all the items we've previously received...
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Skipping previously received items");
      for (int i = 0; i < _lastReceivedItemIndex; i++)
      {
        ItemInfo item = Session.Items.DequeueItem();
        Plugin.Logger.LogDebug(
          $"[{nameof(StoryClient)}] Skipping processing {item.ItemName} ({item.ItemId}), idx {i}/{_lastReceivedItemIndex}"
        );
      }

      // Need to process new items
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Processing new items");
      while (Session.Items.Any())
        HandleItem(Session.Items.DequeueItem());

      // FIXME: ItemReceived events go through if we don't do this.
      //        This is a hack to make sure they all go past before we change State,
      //        otherwise we end up receiving them again (which is especially bad for traps).
      await Task.Delay(5000);

      State = ClientState.Ready;
      return loginResult;
    }
    catch (Exception exception)
    {
      Plugin.Logger.LogError(exception);
      return await Reconnect(tries, maxTries);
    }
  }

  internal Task ReceivePriorItems()
  {
    ThrowIfNotReadyFor(ClientState.ReceivingPriorItems);

    // At this point Session is guaranteed to not be null.

    // Process all previously received items...
    Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Receiving items...");
    State = ClientState.ReceivingPriorItems;

    // ReSharper disable once NullableWarningSuppressionIsUsed
    while (Session!.Items.Any())
    {
      // TODO: async
      HandleInitialItem(Session.Items.DequeueItem());
    }

    UnlockItemPatch.TryUnlockAllBossSongs(true);
    State = ClientState.Ready;
    return Task.CompletedTask;
  }

  internal Task StartPlay()
  {
    if (State != ClientState.Ready)
      throw new InvalidOperationException("Not ready to start play");

    scnBase.GoToScene(GC.SceneLevelSelect);
    return Task.CompletedTask;
  }

  private void HandleInitialItem(ItemInfo itemInfo)
  {
    Plugin.Logger.LogDebug(
      $"[{nameof(StoryClient)}] Processing item initially {itemInfo.ItemName} ({itemInfo.ItemId})"
    );
    foreach (ItemProcessorClientComponent itemProcessorClientComponent in ItemProcessorComponents)
    {
      if (itemProcessorClientComponent.HandleItemInitial(itemInfo))
        break;
    }
    _lastReceivedItemIndex = Session!.Items.Index;
  }

  private void HandleItem(ItemInfo itemInfo)
  {
    Plugin.Logger.LogDebug($"[{nameof(StoryClient)}] Processing item {itemInfo.ItemName} ({itemInfo.ItemId})");
    foreach (ItemProcessorClientComponent itemProcessorClientComponent in ItemProcessorComponents)
    {
      if (itemProcessorClientComponent.HandleItem(itemInfo))
      {
        _lastReceivedItemIndex = Session!.Items.Index;
        return;
      }
    }
    Plugin.Logger.LogWarning(
      $"[{nameof(StoryClient)}] Item '{itemInfo.ItemName}' (ID: {itemInfo.ItemId}) went through all processors without being processed!"
    );
    _lastReceivedItemIndex = Session!.Items.Index;
  }

  private void ThrowIfNotReadyFor(ClientState? wantToGoToState = null)
  {
    if (State == ClientState.Disposed || wantToGoToState == ClientState.Failed)
      throw new InvalidOperationException(
        "Cannot perform any operations on a client that has been disposed or is failed."
      );

    if (wantToGoToState is null)
      return;

    switch (wantToGoToState)
    {
      case ClientState.NotReady:
      case ClientState.CreatingSession:
        // no requirements, default state
        break;
      case ClientState.LoggingIn:
        if (Session is null)
        {
          Plugin.Logger.LogError($"[{nameof(StoryClient)}] Cannot log in without creating session beforehand");
          throw new InvalidOperationException("Cannot log in without creating session beforehand");
        }
        break;
      case ClientState.LoggedIn:
        break;
      case ClientState.ReceivingPriorItems:
        if (Session is null)
        {
          Plugin.Logger.LogError($"[{nameof(StoryClient)}] Cannot recieve prior items in without a session");
          throw new InvalidOperationException("Cannot receieve prior items without a session");
        }
        if (State != ClientState.LoggedIn)
        {
          Plugin.Logger.LogError($"[{nameof(StoryClient)}] Cannot recieve prior items in while logged out");
          throw new InvalidOperationException("Cannot receieve prior items while logged out");
        }
        break;
      case ClientState.Recovering:
        // if (State == ClientState.Recovering)
        // {
        //   Plugin.Logger.LogError($"[{nameof(StoryClient)}] Already recovering");
        //   throw new InvalidOperationException("Already recovering");
        // }
        break;
      default:
        Plugin.Logger.LogError($"[{nameof(StoryClient)}] !?? wantToGoToState {wantToGoToState}");
        throw new ArgumentOutOfRangeException(nameof(wantToGoToState), wantToGoToState, null);
    }
  }

  /// <remarks>
  /// Must call this from main thread, otherwise Unity will crash.
  /// </remarks>
  public void Dispose()
  {
    if (State == ClientState.Disposed)
    {
      Plugin.Logger.LogWarning($"[{nameof(StoryClient)}] Attempted to dispose already disposed client");
      return;
    }

    if (Session?.Socket is not null && Session.Socket.Connected)
    {
      Plugin.Logger.LogInfo($"[{nameof(StoryClient)}] Disconnecting from Archipelago...");
      Task.Run(Session.Socket.DisconnectAsync);
    }

    // Don't return to main menu if we haven't applied any patches yet
    if (
      State
      is ClientState.NotReady
        or ClientState.CreatingSession
        or ClientState.CreatedSession
        or ClientState.LoggingIn
    )
    {
      State = ClientState.Disposed;
      return;
    }

    State = ClientState.Disposed;

    // UnapplyPatchesPatch will unapply patches for us
    scnBase.GoToMainMenu();
  }
}
