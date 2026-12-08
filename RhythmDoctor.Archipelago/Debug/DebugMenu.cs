using System.Diagnostics;

#if DEBUG
namespace RhythmDoctor.Archipelago.Debug;

using SA.GoogleDoc;

public class DebugMenu : MonoBehaviour
{
  private enum ActivatedGUI
  {
    None,
    Main,
    Client,
    Patches,
    Levels,
  }

  private ActivatedGUI _activatedGUI;

  /// <remarks>
  /// Unlike the <see cref="StoryClient"/>'s <see cref="StoryClient.ModifierManagerComponent"/>, traps from this Trap Manager will not be
  /// automatically deleted.
  /// </remarks>
  //internal ArchipelagoTrapManagerClientComponent ArchipelagoTrapManagerClientComponent = new();

  private void Start()
  {
    Notify("Debug menu started");
  }

  private void Notify(string toShow)
  {
    try
    {
      LEDSign.status = toShow;
    }
    catch (NullReferenceException) { }
    Plugin.Logger.LogDebug($"[{nameof(DebugMenu)}] " + toShow);
  }

  private ActivatedGUI GUIButton
  {
    get
    {
      if (Input.GetKeyDown(KeyCode.F3))
        return ActivatedGUI.Main;
      else if (Input.GetKeyDown(KeyCode.F4))
        return ActivatedGUI.Client;
      else if (Input.GetKeyDown(KeyCode.F5))
        return ActivatedGUI.Patches;
      else if (Input.GetKeyDown(KeyCode.F6))
        return ActivatedGUI.Levels;
      return ActivatedGUI.None;
    }
  }

  private void Update()
  {
    ActivatedGUI gui = GUIButton;

    if (Input.GetKeyDown(KeyCode.F11) && Debugger.IsAttached)
    {
      Debugger.Break();
    }

    if (gui == ActivatedGUI.None)
      return;

    _activatedGUI = _activatedGUI == gui ? ActivatedGUI.None : gui;

    Notify($"Toggled activated debug GUI to {_activatedGUI}");
  }

  private void OnGUI()
  {
    switch (_activatedGUI)
    {
      case ActivatedGUI.None:
        break;

      case ActivatedGUI.Main:
        GUI.Box(new Rect(10, 10, 330, 180), "Rhythm Doctor Archipelago Main Debug");

        if (GUI.Button(new Rect(30, 30, 150, 20), "Toggle RD Debug"))
        {
          Notify("Toggling RD Debug to " + !DebugSettings.instance.Debug);
          DebugSettings.instance.Debug = !DebugSettings.instance.Debug;
        }
        if (GUI.Button(new Rect(180, 30, 150, 20), "Dump loc"))
        {
          Notify("-\n-dumping loc-\n-");

          //foreach ((var lang, var content) in Localization.Client.SheetDictionary)
          //{
          //  Plugin.Logger.LogWarning(lang);
          //  Plugin.Logger.LogWarning(Json.Serialize(content));
          //}
        }
        if (GUI.Button(new Rect(30, 90, 300, 20), "Disable Steam Achievements"))
        {
          Notify("Applying disable achievement patch");
          PatchHelper.ApplyPatches(PatchHelper.PATCH_ID_DEBUG, typeof(DisableSteamAchievementsPatch));
        }
        break;
      case ActivatedGUI.Client:
        GUI.Box(new Rect(10, 10, 1830, 900), "Rhythm Doctor Archipelago Client Debug");
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (Plugin.StoryClient is null)
        {
          GUI.TextArea(new Rect(30, 30, 1800, 870), "No client");
          break;
        }

        StoryClient cl = Plugin.StoryClient;
        TrapItemProcessorClientComponent? trapProcessor =
          cl.ItemProcessorComponents.First(
            (itemProcessor) => itemProcessor.GetType() == typeof(TrapItemProcessorClientComponent)
          ) as TrapItemProcessorClientComponent;
        // technically not the correct type but makes it super easy to copy-paste
        // I hope your resolution is at least 1920x1080...
        // csharpier-ignore-start
        GUI.TextArea(
          new Rect(30, 30, 1800, 870),
          $"""
          Client: {cl.GetType().AssemblyQualifiedName} ({cl.LoginInformation.Mode})
          State: {cl.State}
          Login Information: {cl.LoginInformation}
          Slot Data: {cl.Slot}
          ---
          Components: {cl.ClientComponents.Select(__component => __component.GetType().AssemblyQualifiedName).Join()}
          DeathLink Component?: {cl.DeathLinkComponent is not null}
          Trap item processor?: {trapProcessor is not null}
          Last received item index: {cl._lastReceivedItemIndex}
          ---
          Paige stays: {Persistence.GetPaigeEnding()}
          Ian's desktop unlocked: {Persistence.GetIanDesktopLogin()}
          ---
          Prior trap clear local: {string.Join('\n', trapProcessor?._localTrapClearCache)}
          Prior trap clear remote: {string.Join('\n', trapProcessor?._remoteTrapClearCache)}
          ---
          Modifiers (Queue): {cl.ModifierManagerComponent?._modifierQueue.Join()}
          Modifiers (Chosen): {cl.ModifierManagerComponent?._chosenModifiers.Select(__modifier => __modifier.Uid).Join()}
          Modifiers (Compatible): {cl.ModifierManagerComponent?._compatibleModifiers.Select(__modifier => __modifier.Uid).Join()}
          Modifiers (Preview): {cl.ModifierManagerComponent?._previewModifiers.Select(__modifier => __modifier.Uid).Join()}
          Modifiers (Active): {cl.ModifierManagerComponent?._activeModifiers.Select(__modifier => __modifier.Uid).Join()}
          Modifiers (idx pairs): {cl.ModifierManagerComponent?._modifierAndIndexPairs.Join()}
          Modifiers (mod->str): {cl.ModifierManagerComponent?._modifierToStrength.Select((pair) => $"{pair.Key.Uid}->{pair.Value}").Join()}
          """);
        // csharpier-ignore-end
        break;
      case ActivatedGUI.Patches:
        GUI.Box(new Rect(10, 10, 330, 890), "Rhythm Doctor Archipelago Patches Debug");

        if (GUI.Button(new Rect(30, 480, 300, 20), "Unapply post-login patches"))
        {
          Notify("Unapplying post-login patches");
          PatchHelper.UnapplyPostLoginPatches();
        }

        if (GUI.Button(new Rect(30, 510, 300, 20), "Unapply debug patches"))
        {
          Notify("Unapplying debug patches");
          PatchHelper.UnapplyDebugPatches();
        }
        break;
      case ActivatedGUI.Levels:
        GUI.Box(new Rect(10, 10, 330, 300), "Rhythm Doctor Archipelago Levels Debug");

        if (GUI.Button(new Rect(30, 30, 300, 20), "Lock all"))
        {
          Notify("Locking all levels");
          foreach (Level level in Enum.GetValues(typeof(Level)))
          {
            Persistence.SetLevelRank(level, Rank.NotAvailable, true);
          }
          scnBase.GoToScene("scnLevelSelect");
        }

        if (GUI.Button(new Rect(30, 60, 300, 20), "Unlock all"))
        {
          Notify("Unlocking all levels");
          foreach (Level level in Enum.GetValues(typeof(Level)))
          {
            Persistence.SetLevelRank(level, Rank.NotFinished, true);
          }
          scnBase.GoToLevelSelect();
        }

        if (GUI.Button(new Rect(30, 90, 300, 20), "Unlock all entrances"))
        {
          Notify("Unlocking all entrances");

          foreach (Region region in Enum.GetValues(typeof(Region)))
          {
            scnLevelSelect.instance.UnlockEntrance(region);
          }
        }

        if (GUI.Button(new Rect(30, 120, 300, 20), "Unlock level 3-1"))
        {
          Notify("Unlocking 3-1");
          Persistence.SetLevelRank(Level.Garden, Rank.NotFinished);
          scnBase.GoToLevelSelect();
        }

        if (GUI.Button(new Rect(30, 150, 300, 20), "Unlock level 3-2N"))
        {
          Notify("Unlocking 3-2N");
          Persistence.SetLevelRank(Level.Lounge, Rank.NotFinished);
          scnBase.GoToLevelSelect();
        }

        if (GUI.Button(new Rect(30, 180, 300, 20), "S+ selected level"))
        {
          if (scnLevelSelect.instance.selectedEntity is not SelectableCharacter selectableCharacter)
          {
            return;
          }

          Level selectedLevel = selectableCharacter.levels[scnLevelSelect.instance.currentDifficulty];
          Notify($"Setting rank of {selectedLevel} to S+");
          Persistence.SetLevelRank(selectedLevel, Rank.Splus, true);
          Persistence.SetLastPlayedLevel(selectedLevel);
          scnBase.GoToLevelSelect();
        }

        if (GUI.Button(new Rect(30, 210, 300, 20), "Perfect all levels"))
        {
          Notify("Setting rank of all levels to S+");
          foreach (Level level in Enum.GetValues(typeof(Level)))
          {
            Persistence.SetLevelRank(level, Rank.Splus, true);
          }
          scnBase.GoToLevelSelect();
        }

        if (GUI.Button(new Rect(30, 240, 300, 20), "Dump level data"))
        {
          Notify("Dumping level data - check console");
          LogData.Level(RDLevelData.current);
        }

        if (GUI.Button(new Rect(30, 270, 300, 20), "Lock selected level"))
        {
          if (scnLevelSelect.instance.selectedEntity is not SelectableCharacter selectableCharacter)
          {
            return;
          }

          Level selectedLevel = selectableCharacter.levels[scnLevelSelect.instance.currentDifficulty];
          Notify($"Setting rank of {selectedLevel} to NotAvailable");
          Persistence.SetLevelRank(selectedLevel, Rank.NotAvailable, true);

          Persistence.SetLastPlayedLevel(selectedLevel);
          scnBase.GoToLevelSelect();
        }

        break;

      default:
        throw new ArgumentOutOfRangeException();
    }
  }
}
#endif
