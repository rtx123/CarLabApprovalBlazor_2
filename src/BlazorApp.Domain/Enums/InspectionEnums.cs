namespace BlazorApp.Domain.Enums;

/// <summary>Groups of the lab inspection checklist, in the order they appear on the certificate.</summary>
public enum InspectionSection
{
    Inside = 1,
    WarningLamps = 2,
    Outside = 3,
    Lights = 4,
    ExhaustGases = 5,
    TyreSpeedRating = 6
}

/// <summary>Overall condition recorded by the lab (legacy "حالة السيارة").</summary>
public enum VehicleCondition
{
    Conforming = 1,
    Repaired = 2,
    NonConforming = 3
}

/// <summary>Why a vehicle is non-conforming. More than one can apply.</summary>
[Flags]
public enum DamageTypes
{
    None = 0,
    Police = 1,
    Limousine = 2,
    Flooded = 4,
    Armored = 8,
    Crashed = 16,
    Modified = 32,
    Salvage = 64,
    Other = 128
}

/// <summary>Vehicle class; decides which tyre speed rating applies.</summary>
public enum VehicleCategory
{
    Passenger = 1,
    LightTruck = 2,
    HeavyTruck = 3,
    Bus = 4
}
