using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>The order in which machines are listed: by type, as in the config, then by number, which is the order they came to the farm in.</summary>
public static class MachineOrder
{
    public static List<Vehicle> Vehicles(FarmSimulation simulation) => simulation.VehicleTypes.SelectMany(type => simulation.Vehicles.Where(v => v.Type.Id == type.Id)).ToList();

    public static List<FarmImplement> Implements(FarmSimulation simulation) =>
        simulation.ImplementTypes.SelectMany(type => simulation.Implements.Where(i => i.Implement.Type.Id == type.Id)).ToList();
}
