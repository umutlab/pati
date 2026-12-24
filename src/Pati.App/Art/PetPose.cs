using Pati.Core;

namespace Pati.App.Art;

/// <summary>Tek bir karenin çizimi için gereken her şey.</summary>
internal readonly record struct PetPose(
    PetSpecies Species,
    PetAction Action,
    double Clock,
    double ActionTime,
    int Facing,
    double LookX,
    double LookY,
    double Beat,
    double DancePhase,
    double Mouth,
    double Sway);
