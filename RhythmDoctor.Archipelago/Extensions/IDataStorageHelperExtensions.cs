namespace RhythmDoctor.Archipelago.Extensions;

using Newtonsoft.Json.Linq;

internal static class IDataStorageHelperExtensions
{
  internal static async Task InitializeAsync<T>(
    this IDataStorageHelper @this,
    string key,
    Action<T> executeExisting,
    Func<T> valueDoesntExist
  )
  {
    // Manual implementation of asynchronous DataStorageElement.Initialize() here to avoid timeout errors
    // TODO: retry multiple times if we timeout
    // cannot use T? as runtime will fail with 'Can not convert Null to T.'
    JToken valueRaw = await @this[Scope.Slot, key].GetAsync();

    if (valueRaw.Type != JTokenType.Null && valueRaw.Type != JTokenType.Undefined)
    {
      T value = valueRaw.ToObject<T>()!;
      LogTo.Information($"Found {key} state: {value}");
      executeExisting.Invoke(value);
    }
    // TODO: Would love to have DataStorage set here.
    //       [CS0029] Cannot implicitly convert type 'T' to 'Archipelago.MultiClient.Net.Models.DataStorageElement'
    else
    {
      T initializeTo = valueDoesntExist.Invoke();
      //LogTo.Information($"Setting initial {key} state to {initializeTo}");
      LogTo.Warning("*Not actually doing anything here...");
    }
  }
}
