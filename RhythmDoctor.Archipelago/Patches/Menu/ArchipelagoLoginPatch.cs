namespace RhythmDoctor.Archipelago.Patches.Menu;

using System.Text;

// TODO: This script needs a cleanup, maybe don't use scnCLS as base for login?

[HarmonyPatch]
internal static class ArchipelagoLoginPatch
{
  [HarmonyPatch(typeof(scnCLS), nameof(scnCLS.Start))]
  [HarmonyPostfix]
  private static void ConstructArchipelagoMenuPatch(scnCLS __instance)
  {
    // TODO: Need to change applicable text on LevelDetail

    Plugin.Logger.LogInfo("Renaming custom level ward items");

    #region Rename LED sign
    Plugin.Logger.LogInfo("Renaming LED sign");
    GameObject.Find("Canvas/Ward Container/LEDSign Container/WardTitle Text").GetComponent<Text>().text = RDString.Get(
      "archipelago.connectScreenTitle"
    );
    #endregion

    // TODO: This should probably be repurposed into actual description
    #region Hide LevelDetail
    GameObject.Find("/Canvas/LevelDetail").SetActive(false);
    GameObject.Find("/Canvas/LevelDetailBackground Container").SetActive(false);
    #endregion

    #region Rename and delete ward options
    Plugin.Logger.LogInfo("Renaming ward options");
    // Get WardOptions
    scnCLS.WardOption libraryOption = __instance.wardOptions.Find(wardOption =>
      wardOption.name == scnCLS.WardOptionName.Library
    );
    // TODO: ShowAllWardOptions!!!
    scnCLS.WardOption? workshopOption = __instance.wardOptions.Find(wardOption =>
      wardOption.name == scnCLS.WardOptionName.OpenSteamWorkshop
    );
    scnCLS.WardOption? importOption = __instance.wardOptions.Find(wardOption =>
      wardOption.name == scnCLS.WardOptionName.ImportLevels
    );

    if (!Configuration.PriorLoginInformation.HasValue)
    {
      // We need to deselect the Library option first otherwise we get weird issues with UI
      // (Reconnect button will not be visible)
      __instance.ChangeToImportOption();

      // Delete Library option
      if (libraryOption != null)
      {
        libraryOption.rect?.transform.parent?.gameObject.SetActive(false);
        __instance.wardOptions.Remove(libraryOption);
      }
    }
    else
    {
      // Player has connected to AP before, show Reconnect button
      Plugin.Logger.LogInfo($"[{nameof(ArchipelagoLoginPatch)}] Renaming Library to Reconnect option");
      // WardOption.rect returns LibrarySign Container.
      // Library Tab/LibrarySign Container/Button/Text
      Transform reconnectButtonObject = libraryOption.rect.Find("Button");
      Image libraryImage = reconnectButtonObject.Find("Icon Image").GetComponent<Image>();
      libraryImage.sprite = AssetHelper.LoadSprite(
        AssetHelper.AssetType.WardIcons.TYPE,
        AssetHelper.AssetType.WardIcons.RECONNECT
      );
      libraryImage.rectTransform.localScale = new Vector3(1.5f, 1.5f, 1.5f); // looks similar enough to other icons scale
      reconnectButtonObject.Find("Text").GetComponent<Text>().text = RDString.Get("archipelago.button.reconnect");
    }

    // Delete Steam Workshop option
    if (workshopOption != null)
    {
      workshopOption.rect?.transform.parent?.gameObject.SetActive(false);
      __instance.wardOptions.Remove(workshopOption);
    }
    #endregion

    #region Import to Archipelago option
    Plugin.Logger.LogInfo($"[{nameof(ArchipelagoLoginPatch)}] Renaming Import to Archipelago option");
    // WardOption.rect returns ImportSign Container.
    // ImportLevels/ImportSign Container/Button/Text
    Transform importButtonObject = importOption.rect.Find("Button");
    Image importImage = importButtonObject.Find("Icon Image").GetComponent<Image>();
    importImage.sprite = AssetHelper.LoadSprite(
      AssetHelper.AssetType.WardIcons.TYPE,
      AssetHelper.AssetType.WardIcons.ARCHIPELAGO
    );
    importImage.rectTransform.localScale = new Vector3(1.5f, 1.5f, 1.5f); // looks similar enough to other icons scale
    importButtonObject.Find("Text").GetComponent<Text>().text = RDString.Get("archipelago.button.login");
    #endregion

    #region Hiding other Install Levels options
    //Plugin.Logger.LogInfo("Hiding other install levels options");
    //GameObject draggableContent = GameObject.Find("/Canvas/LevelImporter/screen/Contents/Draggable Content");
    //draggableContent.transform.GetChild(0).gameObject.SetActive(false); // notDraggableInstructions
    //draggableContent.transform.GetChild(1).gameObject.SetActive(false); // draggableInstructions
    //draggableContent.transform.GetChild(2).gameObject.SetActive(false); // Browse Button
    //draggableContent.transform.GetChild(3).gameObject.SetActive(true); // AddURL Button
    #endregion

    Plugin.Logger.LogInfo("Disabling DragAndDrop");
    __instance.levelImporter.dragAndDrop.SetActive(false);

    // Fix UI breaking after changing selection
    __instance._currentWardOptionIndex = 0;
  }

  [HarmonyPatch(typeof(scnCLS), nameof(scnCLS.LoadLevelsData))]
  [HarmonyPrefix]
  private static void OverrideLibraryButtonPatch(ref IEnumerator __result, ref bool __runOriginal, scnCLS __instance)
  {
    // TODO: doesn't work for other modes
    __result = null!; // yes this works
    __runOriginal = false;

    LoginInformation? loginInformation = Configuration.PriorLoginInformation;
    if (!loginInformation.HasValue)
    {
      Plugin.Logger.LogWarning(
        $"[{nameof(ArchipelagoLoginPatch)}] Somehow activated Reconnect button with no/invalid login information!! Ignoring..."
      );
      return;
    }

    // emulate standard login flow with information, like in CafeLink
    string text =
      loginInformation.Value.Uri + '\n' + loginInformation.Value.SlotName + '\n' + loginInformation.Value.Password;

    __instance.ChangeToImportOption();
    __instance.SelectWardOption();
    // note we change InputField as opposed to Text because InputField still controls the Text at this point,
    // it will reset Text.text to whatever is in InputField.text.
    __instance
      .levelImporter.transform.Find("screen/Contents/InsertURL Container/URL InputField")
      .GetComponent<InputField>()
      .text = text;
    scnCLS.instance.levelImporter.Install_Public();
  }

  [HarmonyPatch(typeof(LevelImporter), nameof(LevelImporter.Install))]
  [HarmonyPostfix]
  private static IEnumerator OverrideInstallButtonPatch(IEnumerator result, LevelImporter __instance)
  {
    // TODO: Show appropriate errors rather than silently failing

    #region Lock input
    Plugin.Logger.LogInfo("Locking input");
    __instance.cls.CLSPlaySound("sndImportInstallButtonClick");
    __instance.ToggleInsertUrlContainer(false);
    __instance.CurrentContentName = LevelImporter.ContentName.Installing;
    __instance.stoppedInstallCoroutine = false;
    __instance.CanToggleClearButton = false;
    __instance.levelsToInstall = new List<ImportLevel>(__instance.toInstallIS.levels);
    foreach (ImportLevel item in __instance.levelsToInstall)
    {
      item.canToggleRemoveButton = false;
    }
    yield return null;

    // TODO: Let user abandon while trying to connect.
    __instance.stopButton.interactable = false;
    #endregion

    string rawText = __instance
      .transform.Find("screen/Contents/InsertURL Container/URL InputField/Text")
      .GetComponent<Text>()
      .text;
    string[] text = rawText.Split('\n').Select(text => text.Trim()).ToArray();
    Plugin.Logger.LogInfo($"Input: '{text.Join()}' (raw: {Convert.ToBase64String(Encoding.UTF8.GetBytes(rawText))})");

    if (text.Length < 2)
    {
      Plugin.Logger.LogError("URL or Name not input, bailing out");
      // URL or Name are not present, bail out
      __instance.CurrentContentName = LevelImporter.ContentName.LevelsInstalled;
      __instance.cls.CLSPlaySound("sndImportInstallFinish");
      __instance.AddLevelToErrorSection(
        __instance.levelsToInstall[0],
        RDString.Get("archipelago.login.fail.missingInformation")
      );
      yield break;
    }

    string url = text[0];
    string name = text[1];
    string? password = null;
    try
    {
      string rawPassword = text[2];
      if (!rawPassword.IsNullOrWhiteSpace())
      {
        password = text[2];
      }
    }
    catch (IndexOutOfRangeException)
    {
      // No password given.
    }
    Plugin.Logger.LogInfo($"URL: {url}, Slot name: {name}");

    if (url.IsNullOrWhiteSpace() || name.IsNullOrWhiteSpace())
    {
      // Invalid information, bail out
      Plugin.Logger.LogError("Invalid information, bailing out");
      goto BailOut;
    }

    // FIXME: When AP.NET supports secure websockets, change to WSS
    // Attempt to log in with the information given.
    Plugin.Logger.LogInfo($"[{nameof(ArchipelagoLoginPatch)}] Creating client");
    // TODO: use URIs. `new Uri($"ws://{url}")` likes throwing errors..
    LoginInformation loginInformation = new(Mode.Main, url, name, password);
    Configuration.PriorLoginInformation = loginInformation;
    Plugin.StoryClient = new StoryClient(loginInformation);
    Plugin.StoryClient.CreateSession();

    // Should be safe in this context
    Task<LoginResult> login = Task.Run(Plugin.StoryClient.Login);
    yield return new WaitUntil(() => login.IsCompleted);

    if (login.IsCanceled || login.IsFaulted)
    {
      string fault = login.IsFaulted
        // ReSharper disable once NullableWarningSuppressionIsUsed
        ? login.Exception!.ToString()
        : "false";
      Plugin.Logger.LogError(
        $"[{nameof(ArchipelagoLoginPatch)}] Login has cancelled or faulted (cancel: {login.IsCanceled} / fault: {fault})"
      );
      goto Failure;
    }

    switch (login.Result)
    {
      case LoginSuccessful:
        Plugin.Logger.LogInfo($"[{nameof(ArchipelagoLoginPatch)}] Logged in!");
        __instance.cls.CLSPlaySound("sndImportInstallFinish");
        yield return null;

        UnpatchMenuPatch();

        Task receivePriorItems = Plugin.StoryClient.ReceivePriorItems();
        yield return new WaitUntil(() => receivePriorItems.IsCompleted);
        Plugin.StoryClient.StartPlay();
        yield break;
      case LoginFailure fail:
        Plugin.Logger.LogError(
          $"Got LoginFailure: {string.Join(", ", fail.ErrorCodes)} / {string.Join(", ", fail.Errors)}"
        );
        goto Failure;
    }

    Plugin.Logger.LogWarning("Got to the end of OverrideInstallButtonPatch - this should never happen!");
    yield break;
    // csharpier-ignore-start
    Failure:
      Plugin.Logger.LogError("Login failed (Login)");
      UnapplyPatchesPatch.TearDownClientPluginPatch();
      // ReSharper disable once ConstantConditionalAccessQualifier
      Plugin.StoryClient?.Dispose();
      Plugin.StoryClient = null!;
      BailOut:
        // Bail out
        __instance.CurrentContentName = LevelImporter.ContentName.LevelsInstalled;
        __instance.cls.CLSPlaySound("sndImportInstallFinish");
        // TODO: Show all loginFailure.Errors
        //__instance.AddLevelToErrorSection(__instance.levelsToInstall[0], "Failed to login"); // not showing anything
        __instance.transform.Find("screen/Contents/Top Panel/Title Text").GetComponent<Text>().text = RDString.Get("archipelago.login.fail.title");
        yield break;
    // csharpier-ignore-end
  }

  [HarmonyPatch(typeof(scnCLS), nameof(scnCLS.Exit))]
  [HarmonyPostfix]
  private static void UnpatchMenuPatch()
  {
    PatchHelper.UnapplyArchipelagoMenuPatch();
  }

  [HarmonyPatch(typeof(scnCLS), nameof(scnCLS.SelectWardOption))]
  [HarmonyPostfix]
  private static void CustomSelectOptionPatch(ref bool __runOriginal, scnCLS __instance)
  {
    __runOriginal = false;
    switch (__instance.CurrentWardOption.name)
    {
      case scnCLS.WardOptionName.Library:
      case scnCLS.WardOptionName.OpenSteamWorkshop:
        // It should not be possible to select these, but just in case.
        Plugin.Logger.LogWarning("Library/Steam Workshop selected in Archipelago login screen");
        return;
      default:
        // Exit or import options
        __runOriginal = true;
        break;
    }
  }

  [HarmonyPatch(typeof(LevelImporter), nameof(LevelImporter.Showing), MethodType.Setter)]
  [HarmonyPostfix]
  private static void ArchipelagoImportScreenPatch()
  {
    GameObject levelImporterObject = scnCLS.instance.levelImporter.gameObject;
    GameObject screenObject = levelImporterObject.transform.Find("screen").gameObject;
    GameObject contentsObject = screenObject.transform.Find("Contents").gameObject;

    GameObject urlContainerObject = contentsObject.transform.Find("InsertURL Container").gameObject;
    GameObject addButtonObject = urlContainerObject.transform.Find("Add Button").gameObject;
    GameObject urlInputFieldContainerObject = urlContainerObject.transform.Find("URL InputField").gameObject;
    GameObject placeholderObject = urlInputFieldContainerObject.transform.Find("Placeholder").gameObject;
    Text placeholderText = placeholderObject.GetComponent<Text>();
    Text instructionsText = urlContainerObject.transform.Find("Instructions").GetComponent<Text>();
    Text addButtonText = addButtonObject.transform.Find("Text").GetComponent<Text>();

    // Open the "INSTALL LEVELS" screen
    contentsObject.transform.Find("Draggable Content/AddURL Button").GetComponent<Button>().onClick.Invoke();

    // Rename the top bar from "INSTALL LEVELS" to "ARCHIPELAGO LOGIN"
    contentsObject.transform.Find("Top Panel/Title Text").GetComponent<Text>().text = RDString.Get(
      "archipelago.login.menu.title"
    );

    // FIXME: This removes the button to go back a page but the user can still use the 'escape' keybind
    urlContainerObject.transform.Find("Cancel Button").gameObject.SetActive(false);

    instructionsText.text = RDString.Get("archipelago.login.menu.instructions");
    placeholderText.text = RDString.Get("archipelago.login.menu.hint");
    addButtonText.text = RDString.Get("archipelago.login.menu.connectButton");
  }

  [HarmonyPatch(typeof(LevelImporter), nameof(LevelImporter.ValidateUrl))]
  [HarmonyPrefix]
  private static void StubValidateUrlPatch(ref bool __runOriginal, LevelImporter __instance)
  {
    // Seems to be called on the "install" button being clicked.
    // Redirect it to our login patch.
    __runOriginal = false;
    __instance.Install_Public();
  }

  [HarmonyPatch(typeof(LevelImporter), nameof(LevelImporter.CanDragAndDrop), MethodType.Getter)]
  [HarmonyPrefix]
  private static void DisableDragAndDropInstallGetPatch(ref bool __result, ref bool __runOriginal)
  {
    __runOriginal = false;
    __result = false;
  }

  [HarmonyPatch(typeof(LevelImporter), nameof(LevelImporter.CanDragAndDrop), MethodType.Setter)]
  [HarmonyPrefix]
  private static void DisableDragAndDropInstallSetPatch(ref bool __runOriginal)
  {
    __runOriginal = false;
  }

  [HarmonyPatch(typeof(scnCLS), nameof(scnCLS.Awake))]
  [HarmonyTranspiler]
  private static IEnumerable<CodeInstruction> AlwaysShowImportOptionPatch(IEnumerable<CodeInstruction> instructions)
  {
    return new CodeMatcher(instructions)
      .MatchForward(
        false,
        new CodeMatch(OpCodes.Call, AccessTools.PropertyGetter(typeof(scnBase), nameof(scnBase.isSteamDeck)))
      )
      .ThrowIfInvalid("Couldn't find scnBase.isSteamDeck")
      .SetOpcodeAndAdvance(OpCodes.Ldc_I4_0) // IL: if false skip removing import option
      .InstructionEnumeration();
  }
}
