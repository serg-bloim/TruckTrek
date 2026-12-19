using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafi;
using Mafi.Collections;
using Mafi.Core;
using Mafi.Core.Buildings.Ramps;
using Mafi.Core.Buildings.Storages;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Dynamic;
using Mafi.Core.PathFinding.Goals;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Research;
using Mafi.Core.UnlockingTree;
using Mafi.Core.Utils;
using Mafi.Core.Vehicles;
using Mafi.Localization;
using Mafi.Unity;
using Mafi.Unity.Ui;
using Mafi.Unity.Ui.Hud.Search;
using Mafi.Unity.Ui.Inspectors;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.UiStatic.Inspectors.Vehicles;
using RTG;
using UnityEngine;

namespace TruckTrek;

class Patches
{
    private static ConditionalWeakTable<object, object> heap = new();
    private static int HISTORY_MAX_STEPS = 10;

    [HarmonyPatchCategory(TruckTrek.HARMONY_PATCH_CATEGORY)]
    [HarmonyPatch(typeof(RobustNavHelper))]
    [HarmonyPatch("handleNavigationState")]
    class RobustNavHelper_handleNavigationState
    {
        static void Postfix(RobustNavResult? __0, Option<Vehicle> ___m_vehicle, Option<IVehicleGoalFull> ___m_goal)
        {
            var result = __0;
            if (result == RobustNavResult.GoalReachedSuccessfully)
            {
                if (___m_vehicle.HasValue && ___m_goal.HasValue)
                    OnVehicleArrived(___m_vehicle.Value, ___m_goal.Value);
                else
                    Utils.Log($"Error during vehicle ({___m_vehicle}) arrival to {___m_goal}");
            }
        }
    }
    
    [HarmonyPatchCategory(TruckTrek.HARMONY_PATCH_CATEGORY)]
    [HarmonyPatch(typeof(VehicleInspector<Vehicle>))]
    [HarmonyPatch("OnDeactivated")]
    class InspectorPatch_OnDeactivated
    {
        static void Postfix(VehicleInspector<Vehicle> __instance)
        {
            try
            {
                var multiLineOverlayRendererHelper = heap.GetValue(__instance, _ => new MultiLineOverlayRendererHelper(__instance.Context.LinesFactory)) as MultiLineOverlayRendererHelper;
                multiLineOverlayRendererHelper.ClearLines();
                heap.Remove(__instance);
            }
            catch (Exception e)
            {
                Utils.Exception(e, "Error");
            }
        }
    }

    [HarmonyPatchCategory(TruckTrek.HARMONY_PATCH_CATEGORY)]
    [HarmonyPatch(typeof(VehicleInspector<Vehicle>))]
    [HarmonyPatch("RenderUpdate")]
    class InspectorPatch_RenderUpdate
    {
        static void Postfix(VehicleInspector<Vehicle> __instance, Option<Transform> ___m_renderedEntityTransform)
        {
            try
            {
                var vehicle = __instance.Entity;
                if (vehicle != null)
                {
                    var multiLineOverlayRendererHelper = heap.GetValue(__instance, _ => new MultiLineOverlayRendererHelper(__instance.Context.LinesFactory)) as MultiLineOverlayRendererHelper;
                    var vehicleStops = heap.GetValue(vehicle, _ => new Queue<VehicleStop>()) as Queue<VehicleStop>;
                    multiLineOverlayRendererHelper.ClearLines();
                    // The trail is part of the "Truck links" overlay. The stop history keeps being recorded
                    // meanwhile, so the trail is already there when the overlay is switched on.
                    if (!TruckLinksOverlay.IsShown) return;
                    var baseColorFrom = Color.yellow.KeepAllButAlpha(0.05f);
                    var baseColorTo = Color.darkOrange.KeepAllButAlpha(0.6f);
                    var i = 0;
                    var n = vehicleStops.Count;
                    foreach (var (from, to) in vehicleStops.ZipWithNext())
                    {
                        var progress = (float)i++ / n;
                        var color = baseColorFrom.Lerp(baseColorTo, progress);
                        var width = .1f.Lerp(.6f, progress);
                        multiLineOverlayRendererHelper.AddLine(from.Goal.GetGoalPosition(), to.Goal.GetGoalPosition(), width, color);
                    }

                    if (vehicleStops.IsNotEmpty() && ___m_renderedEntityTransform.HasValue)
                    {
                        var from = vehicleStops.Last().Goal.GetGoalPosition();
                        var to = ___m_renderedEntityTransform.Value.position.ToTile3f();
                        multiLineOverlayRendererHelper.AddLine(from, to, 0.6f, baseColorTo);
                    }
                }
            }
            catch (Exception e)
            {
                Utils.Exception(e, "Error");
            }
        }
    }

    static void OnVehicleArrived(Vehicle vehicle, IVehicleGoalFull goal)
    {
        var vehicleStops = heap.GetValue(vehicle, _ => new Queue<VehicleStop>()) as Queue<VehicleStop>;
        vehicleStops.Enqueue(new VehicleStop(vehicle, goal));
        while (vehicleStops.Count > HISTORY_MAX_STEPS) vehicleStops.Dequeue();
    }
}

internal class VehicleStop(Vehicle vehicle, IVehicleGoalFull goal)
{
    public readonly Vehicle Vehicle = vehicle;
    public readonly IVehicleGoalFull Goal = goal;
}