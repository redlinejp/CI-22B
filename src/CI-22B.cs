using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CI22B
{
    [BepInPlugin(Id, "CI-22B Cricket", "1.4.0")]
    [BepInProcess("NuclearOption.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        const string Id = "local.nuclearoption.ci22b";
        internal const string Key = Code;
        internal const string Code = "CI-22B";
        const int PrefabId = 0x43493242;
        static readonly FieldInfo Cache = AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache");
        static ManualLogSource log;
        static AircraftDefinition stock, variant;
        static AircraftParameters parameters;
        static Encyclopedia book;
        static GameObject parent;
        static bool registered;
        static readonly List<Mesh> meshes = new List<Mesh>();
        Harmony patches;

        void Awake()
        {
            log = Logger;
            patches = new Harmony(Id);
            try
            {
                patches.PatchAll(typeof(Plugin).Assembly);
                log.LogInfo("Ready for offline flight. " + typeof(Plugin).Assembly.Location);
            }
            catch (Exception error)
            {
                patches.UnpatchSelf();
                log.LogError(error);
            }
        }

        static bool LocalFlight()
        {
            var net = NetworkManagerNuclearOption.i;
            return net && net.Server != null && net.Server.Active && !net.Server.Listening &&
                   (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Encyclopedia);
        }

        // The offline host starts before map, camera and inventory initialization. Register at
        // this boundary only. An online host also has a local client, so IsHost is insufficient.
        [HarmonyPatch(typeof(GameManager), "SetGameState")]
        static class ChangeState
        {
            static void Postfix()
            {
                try
                {
                    if (!LocalFlight()) { Unregister(); return; }
                    Register();
                }
                catch (Exception ex)
                {
                    Unregister();
                    log.LogError("Stock aircraft remain available. CI-22B Cricket could not be prepared. " + ex);
                }
            }
        }

        static void Register()
        {
            var next = Encyclopedia.i;
            if (registered && next == book && book.aircraft.Contains(variant)) return;
            if (!next || next.aircraft == null || next.IndexLookup == null || Encyclopedia.Lookup == null || Cache == null)
                throw new InvalidOperationException("The aircraft catalog is unavailable.");
            var source = next.aircraft.Find(a => a && a.jsonKey == "COIN");
            if (!source || !source.unitPrefab || !source.IsAllowed(true))
                throw new InvalidOperationException("No installed CI-22 template.");
            if (book != next || stock != source)
            {
                Unregister();
                Release();
                book = next;
                stock = source;
            }
            UnitDefinition other;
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

        static void Bake()
        {
            Coating.VerifyCatalog();
            // Inactive at the moment of cloning. An active temporary aircraft would run
            // physics registration and NetworkIdentity.Awake on the template itself.
            var timer = System.Diagnostics.Stopwatch.StartNew();
            parent = new GameObject("CI-22B Cricket templates");
            parent.SetActive(false);
            Object.DontDestroyOnLoad(parent);
            try
            {
                variant = Object.Instantiate(stock);
                variant.name = Key;
                variant.jsonKey = Key;
                variant.code = Code;
                variant.unitName = Code + " Cricket";
                variant.WorkshopTag = variant.unitName;
                // The designation and separate prefab ID are the variant's save
                // identifiers. Neither is shared with the stock COIN aircraft.
                parameters = Object.Instantiate(stock.aircraftParameters);
                parameters.name = "CI22BParameters";
                parameters.aircraftName = variant.unitName;
                // Preserve an already registered chart if the mission was
                // initialized first. A new GenerateCharts pass can assign its
                // own ID to the separate airfoil with the same section curve.
                for(int i=0;i<parameters.airfoils.Length;i++)
                    parameters.airfoils[i].id=stock.aircraftParameters.airfoils[i].id;
                variant.aircraftParameters=parameters;
                variant.description = "Straight wings, four upright wing pylons and twin vertical fins supporting a wider high tailplane. Retains the CI-22's engine and lower fuselage mounts. Uses a separate airframe reserve.";
                variant.dontAutomaticallyAddToEncyclopedia = true;
                variant.mass = stock.mass;
                variant.mapIcon = MakeIcon();
                var copy = Object.Instantiate(stock.unitPrefab, parent.transform, false);
                copy.name = Key;
                copy.SetActive(true);
                var plane = copy.GetComponent<Aircraft>();
                var token = copy.GetComponent<NetworkIdentity>();
                if (!plane || !token || copy.activeInHierarchy || token.IsSpawned || token.SpawnedFromInstantiate ||
                    !token.IsPrefab || plane.definition != stock)
                    throw new InvalidOperationException("Unexpected Cricket template state.");
                token.PrefabHash = PrefabId;
                ((Unit)plane).definition = variant;
                variant.unitPrefab = copy;
                Airframe.Build(plane, meshes);
                Aerodynamics.FitResponse(plane,stock.unitPrefab.GetComponent<Aircraft>());
                // The full-size stock axle ends also poke through the wing tops when stowed.
                ClosedBayView.Bind(plane);
                log.LogInfo("Prepared " + meshes.Count + " private meshes in " + timer.ElapsedMilliseconds + " ms.");
            }
            catch
            {
                Release();
                throw;
            }
        }

        static void Unregister()
        {
            registered = false;
            if (!variant) return;
            if (book && book.aircraft.Remove(variant)) Cache.SetValue(book, null);
            UnitDefinition item;
            if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(Key, out item) && item == variant)
                Encyclopedia.Lookup.Remove(Key);
            if (!book || book.IndexLookup == null) return;
            // Never renumber another mod's entries. Normally our entry is always last.
            int index = book.IndexLookup.IndexOf(variant);
            if (index < 0) return;
            if (index == book.IndexLookup.Count - 1) book.IndexLookup.RemoveAt(index);
            else book.IndexLookup[index] = null;
            ((INetworkDefinition)variant).LookupIndex = null;
            log.LogInfo("Removed CI-22B Cricket from the offline catalog.");
        }

        static void Release()
        {
            ReleasePaint();
            if (parent) Object.Destroy(parent);
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            meshes.Clear();
            if (variant) Object.Destroy(variant);
            if (parameters) Object.Destroy(parameters);
            parameters=null;
            if (symbol) Object.Destroy(symbol);
            if (silhouette) Object.Destroy(silhouette);
            symbol=null;
            silhouette=null;
            parent = null;
            variant = null;
        }

        void OnDestroy()
        {
            if (patches != null) patches.UnpatchSelf();
            Unregister();
            Release();
        }

        static bool InMission()
        {
            return registered && GameManager.gameState == GameState.SinglePlayer && LocalFlight();
        }

        // The built-in livery list stays available. The game's metadata
        // match now requires the variant's own WorkshopTag or unitName.
        // Also handle a CI-22 Workshop ID stored by an older loadout.
        [HarmonyPatch(typeof(Aircraft), "SetLiveryKey")]
        static class LiverySelection
        {
            static void Prefix(Aircraft __instance,ref LiveryKey __0)
            {
                if(__0.Type==LiveryKey.KeyType.Builtin || !registered ||
                   !ReferenceEquals(__instance.definition,variant) || !LocalFlight())return;
                FactionHQ hq=__instance.NetworkHQ;
                Faction faction=hq?hq.faction:null;
                var options=new List<ValueTuple<LiveryKey,string>>();
                LoadoutSelector.GetLiveryOptions(options,variant,faction?faction.factionName:"",true);
                foreach(var item in options)if(item.Item1.Equals(__0))return;
                int fallback=faction?parameters.GetFirstLiveryForFaction(faction):0;
                __0=new LiveryKey(fallback>=0 && fallback<parameters.liveries.Count?fallback:0);
            }
        }

        static bool Allowed(FactionHQ hq)
        {
            return hq && hq.restrictedAircraft != null &&
                  !hq.restrictedAircraft.Contains(stock.jsonKey) && !hq.restrictedAircraft.Contains(Key);
        }

        [HarmonyPatch(typeof(Airbase), "GetAvailableAircraft")]
        static class Available
        {
            static void Postfix(Airbase __instance, List<AircraftDefinition> __result)
            {
                if (!InMission() || __result == null || !__result.Contains(stock) ||
                    __result.Contains(variant) || !Allowed(__instance.CurrentHQ)) return;
                __result.Add(variant);
            }
        }

        // Only substitute at the hangar size/type check. The caller retains the exact
        // definition the player purchased for the actual spawn and subsequent recovery.
        [HarmonyPatch(typeof(Hangar), "CanSpawnAircraft")]
        static class Fits
        {
            static bool Prefix(Hangar __instance, ref AircraftDefinition __0, ref bool __result)
            {
                if (!ReferenceEquals(__0,variant) || !InMission()) return true;
                // Eligibility can change between opening the picker and pressing Fly.
                var site=__instance.parentAirbase;
                if (site && !Allowed(site.CurrentHQ)) { __result=false; return false; }
                __0=stock;
                return true;
            }
        }
    }
}
