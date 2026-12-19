using System;
using Mafi;
using Mafi.Collections;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Vehicles;
using Mafi.Core.Vehicles.Trucks;
using Mafi.Localization;
using Mafi.Unity.InfoOverlays;

namespace TruckTrek;

/// <summary>
/// Entry in the game's overlays panel. While it is shown, a selected building (see <see cref="BuildingTruckLinks"/>)
/// gets lines to the trucks that are coming to load from it or unload into it, and those trucks are coloured
/// (orange: loading, green: unloading) while every other entity turns gray.
/// </summary>
[GlobalDependency(RegistrationMode.AsEverything, false, false)]
public class TruckLinksOverlay : IInfoOverlay
{
    private static readonly ColorRgba LoadRgba = new(1f, 0.55f, 0.1f, 1f);
    private static readonly ColorRgba UnloadRgba = new(0.25f, 0.9f, 0.35f, 1f);

    private readonly VehiclesManager m_vehiclesManager;
    private readonly InfoOverlaysManager m_overlaysManager;
    private readonly Dict<Truck, ColorRgba> m_truckColors = new();

    /// <summary>Whether the overlay is currently shown. Read on the main thread when drawing the lines.</summary>
    public static bool IsShown { get; private set; }

    private static TruckLinksOverlay s_instance;

    public int Order => 90;

    public LocStrFormatted Title => "Truck links".AsLoc();

    public string IconPath => "Assets/Unity/UserInterface/General/LogisticsOn.svg";

    public InfoOverlayLegend Legend { get; }

    public bool FadesColorChanges => false;

    public InfoOverlayTiming Timing => InfoOverlayTiming.AlwaysLive;

    public TruckLinksOverlay(VehiclesManager vehiclesManager, InfoOverlaysManager overlaysManager)
    {
        m_vehiclesManager = vehiclesManager;
        m_overlaysManager = overlaysManager;
        Legend = new InfoOverlayLegend(
            ImmutableArray<InfoOverlayLegendScale>.Empty,
            ImmutableArray.Create(
                new InfoOverlayLegendItem(LoadRgba, "Truck coming to load from the selected building".AsLoc()),
                new InfoOverlayLegendItem(UnloadRgba, "Truck coming to unload into the selected building".AsLoc())));
        s_instance = this;
    }

    /// <summary>Called when a building inspector opens or closes, so the shown overlay recolours the trucks.</summary>
    public static void OnInspectedBuildingsChanged()
    {
        var self = s_instance;
        self?.m_overlaysManager.ReapplySelection(self);
    }

    public bool IsAvailable() => true;

    public void FillTerrainMaterialColors(ColorRgba[] outColorsBySlimId)
    {
    }

    // Candidates must be decided by type alone: all trucks, coloured only when linked to an inspected building.
    public bool IsCandidate(IEntity entity) => entity is Truck;

    public void BeginRefresh(bool showsLiveValues)
    {
        IsShown = true;
        m_truckColors.Clear();
        try
        {
            var buildings = BuildingTruckLinks.InspectedBuildings;
            if (buildings.Count == 0) return;
            foreach (var truck in m_vehiclesManager.Trucks)
            {
                if (truck.IsDestroyed) continue;
                foreach (var building in buildings)
                {
                    var link = BuildingTruckLinks.FindLink(truck, building);
                    if (link == BuildingTruckLinks.Link.None) continue;
                    m_truckColors[truck] = link == BuildingTruckLinks.Link.Load ? LoadRgba : UnloadRgba;
                    break;
                }
            }
        }
        catch (Exception e)
        {
            Utils.Exception(e, "TruckTrek: failed to collect linked trucks");
        }
    }

    public void CollectEntity(IEntity entity, Dict<IRenderedEntity, ColorRgba> outColors)
    {
        if (entity is Truck truck && m_truckColors.TryGetValue(truck, out var color))
        {
            outColors[truck] = color;
        }
    }

    public void CollectAddedEntity(IEntity entity, Dict<IRenderedEntity, ColorRgba> outColors) => CollectEntity(entity, outColors);

    public void FinishRefresh(bool resetScale, Dict<IRenderedEntity, ColorRgba> outColors)
    {
    }

    public void ReleaseRefresh()
    {
        IsShown = false;
        m_truckColors.Clear();
    }
}
