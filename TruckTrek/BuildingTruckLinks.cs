using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafi;
using Mafi.Core;
using Mafi.Core.Buildings.OreSorting;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Dynamic;
using Mafi.Core.Entities.Static;
using Mafi.Core.Vehicles;
using Mafi.Core.Vehicles.Jobs;
using Mafi.Core.Vehicles.Trucks;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiStatic.Inspectors.Vehicles;
using UnityEngine;

namespace TruckTrek;

/// <summary>
/// While a building inspector is open and the <see cref="TruckLinksOverlay"/> is shown, draws a line from the
/// building to every truck that has a cargo job targeting it: trucks coming to load from it (orange) and trucks
/// coming to unload into it (green).
/// </summary>
class BuildingTruckLinks
{
    /// <summary>Buildings whose inspector is open right now, used by the overlay to colour their trucks.</summary>
    public static readonly HashSet<IStaticEntity> InspectedBuildings = new();

    private static readonly Color LoadColor = new(1f, 0.55f, 0.1f, 0.75f);
    private static readonly Color UnloadColor = new(0.25f, 0.9f, 0.35f, 0.75f);
    private const float LINE_WIDTH = 0.3f;

    // The game exposes none of these publicly, so read them through cached delegates.
    private static readonly Func<PathFindingEntity, VehicleJobsSequence> getJobs =
        AccessTools.MethodDelegate<Func<PathFindingEntity, VehicleJobsSequence>>(AccessTools.PropertyGetter(typeof(PathFindingEntity), "Jobs"));

    private static readonly Func<CargoPickUpJob, RegisteredOutputBuffer> getPickUpBuffer =
        AccessTools.MethodDelegate<Func<CargoPickUpJob, RegisteredOutputBuffer>>(AccessTools.PropertyGetter(typeof(CargoPickUpJob), "OutputBuffer"));

    private static readonly Func<CargoDeliveryJob, RegisteredInputBuffer> getDeliveryBuffer =
        AccessTools.MethodDelegate<Func<CargoDeliveryJob, RegisteredInputBuffer>>(AccessTools.PropertyGetter(typeof(CargoDeliveryJob), "InputBuffer"));

    private static readonly FieldInfo mixedDeliveryTargetField = AccessTools.Field(typeof(MixedCargoDeliveryJob), "m_targetPlant");

    private class State
    {
        public MultiLineOverlayRendererHelper Lines;
        public Action<GameTime> OnRender;
        public IStaticEntity Building;
        public bool Subscribed;
    }

    private static readonly ConditionalWeakTable<object, State> states = new();

    internal enum Link
    {
        None,
        Load,
        Unload,
    }

    [HarmonyPatchCategory(TruckTrek.HARMONY_PATCH_CATEGORY)]
    [HarmonyPatch]
    class Activate
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(BaseInspector<IEntity>), "Activate", Type.EmptyTypes);

        static void Postfix(BaseInspector<IEntity> __instance)
        {
            try
            {
                // Only buildings. Vehicles have their own trail overlay.
                if (__instance.Entity is not IStaticEntity building) return;

                var state = states.GetValue(__instance, _ => new State());
                if (state.Subscribed) return;
                state.Lines ??= new MultiLineOverlayRendererHelper(__instance.Context.LinesFactory);
                state.Building = building;
                InspectedBuildings.Add(building);
                state.OnRender = _ => Render(__instance, state);
                __instance.Context.GameLoopEvents.RenderUpdate.AddNonSaveable(__instance, state.OnRender);
                state.Subscribed = true;
                TruckLinksOverlay.OnInspectedBuildingsChanged();
            }
            catch (Exception e)
            {
                Utils.Exception(e, "TruckTrek: failed to start building truck links");
            }
        }
    }

    [HarmonyPatchCategory(TruckTrek.HARMONY_PATCH_CATEGORY)]
    [HarmonyPatch]
    class Deactivate
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(BaseInspector<IEntity>), "Deactivate");

        static void Postfix(BaseInspector<IEntity> __instance)
        {
            try
            {
                if (!states.TryGetValue(__instance, out var state) || !state.Subscribed) return;
                __instance.Context.GameLoopEvents.RenderUpdate.RemoveNonSaveable(__instance, state.OnRender);
                state.Lines.ClearLines();
                state.Subscribed = false;
                if (state.Building != null) InspectedBuildings.Remove(state.Building);
                state.Building = null;
                TruckLinksOverlay.OnInspectedBuildingsChanged();
            }
            catch (Exception e)
            {
                Utils.Exception(e, "TruckTrek: failed to stop building truck links");
            }
        }
    }

    private static void Render(BaseInspector<IEntity> inspector, State state)
    {
        try
        {
            state.Lines.ClearLines();
            if (!TruckLinksOverlay.IsShown) return;
            if (inspector.Entity is not IStaticEntity building || building.IsDestroyed) return;

            var buildingPos = building.Position3f;
            foreach (var truck in inspector.Context.VehiclesManager.Trucks)
            {
                if (truck.IsDestroyed) continue;
                var link = FindLink(truck, building);
                if (link == Link.None) continue;
                state.Lines.AddLine(truck.Position3f, buildingPos, LINE_WIDTH, link == Link.Load ? LoadColor : UnloadColor);
            }
        }
        catch (Exception e)
        {
            Utils.Exception(e, "TruckTrek: failed to draw building truck links");
        }
    }

    /// <summary>Whether any job queued on the truck loads from or unloads into the building.</summary>
    internal static Link FindLink(Truck truck, IStaticEntity building)
    {
        var jobs = getJobs(truck);
        if (jobs == null) return Link.None;
        for (var i = 0; i < jobs.Count; i++)
        {
            switch (jobs[i])
            {
                case CargoPickUpJob pickUp when getPickUpBuffer(pickUp)?.Entity == building:
                    return Link.Load;
                case CargoDeliveryJob delivery when getDeliveryBuffer(delivery)?.Entity == building:
                    return Link.Unload;
                case MixedCargoDeliveryJob mixed when ReferenceEquals(mixedDeliveryTargetField.GetValue(mixed), building):
                    return Link.Unload;
            }
        }

        return Link.None;
    }
}
