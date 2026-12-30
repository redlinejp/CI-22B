using System;
using Mirage;
using NuclearOption.Networking;

namespace CI22B
{
    public sealed partial class Plugin
    {
        static void Register()
        {
            var next = Encyclopedia.i;
            if (!next || next.aircraft == null || next.IndexLookup == null || Encyclopedia.Lookup == null || Cache == null)
                throw new InvalidOperationException("The aircraft catalog is unavailable.");
            var source = next.aircraft.Find(a => a && a.jsonKey == "COIN");
            if (!source || !source.unitPrefab || !source.IsAllowed(true))
                throw new InvalidOperationException("No installed CI-22 template.");
            // The game can rebuild one lookup in place without replacing the
            // encyclopedia. Check ownership and the actual network index too.
            UnitDefinition other;
            if (registered && book == next && source == stock && variant &&
                next.aircraft.Contains(variant) && Encyclopedia.Lookup.TryGetValue(Key, out other) && other == variant)
            {
                int index = next.IndexLookup.IndexOf(variant);
                if (index >= 0 && ((INetworkDefinition)variant).LookupIndex == index) return;
            }
            if (book != next || stock != source)
            {
                Unregister();
                Release();
                book = next;
                stock = source;
            }
            if ((Encyclopedia.Lookup.TryGetValue(Key, out other) && other != variant) ||
                book.aircraft.Exists(a => a && a != variant && (a.jsonKey == Key || a.code == Code)))
                throw new InvalidOperationException("Another aircraft already uses " + Key + " or " + Code);
            foreach (var definition in Encyclopedia.Lookup.Values)
            {
                if (!definition || !definition.unitPrefab || definition == variant) continue;
                var token = definition.unitPrefab.GetComponent<NetworkIdentity>();
                if (token && token.PrefabHash == PrefabId)
                    throw new InvalidOperationException("Another template uses the CI-22B Cricket prefab ID.");
            }

            if (!variant) Bake();
            if (!book.IndexLookup.Contains(variant)) book.IndexLookup.Add(variant);
            ((INetworkDefinition)variant).LookupIndex = book.IndexLookup.IndexOf(variant);
            Encyclopedia.Lookup[Key] = variant;
            if (!book.aircraft.Contains(variant)) book.aircraft.Add(variant);
            Cache.SetValue(book, null);
            registered = true;
            log.LogInfo("Registered " + variant.unitName + " for " + GameManager.gameState +
                        " at index " + ((INetworkDefinition)variant).LookupIndex);
        }

        static void Unregister()
        {
            registered = false;
            if (!variant) return;
            ((INetworkDefinition)variant).LookupIndex = null;
            if (book && book.aircraft != null && book.aircraft.Remove(variant) && Cache != null)
                Cache.SetValue(book, null);
            UnitDefinition item;
            if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(Key, out item) && item == variant)
                Encyclopedia.Lookup.Remove(Key);
            if (!book || book.IndexLookup == null) return;
            // Never renumber another mod's entries. Normally our entry is always last.
            int index = book.IndexLookup.IndexOf(variant);
            if (index < 0) return;
            if (index == book.IndexLookup.Count - 1) book.IndexLookup.RemoveAt(index);
            else book.IndexLookup[index] = null;
            log.LogInfo("Removed CI-22B Cricket from the offline catalog.");
        }
    }
}
