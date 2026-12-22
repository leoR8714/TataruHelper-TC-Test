using System;
using System.Reflection;

namespace AnoMech.Cn;

internal static class CnTerritorySync
{
    internal static Action<uint> Bind(object scopedService)
    {
        ArgumentNullException.ThrowIfNull(scopedService);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var visible = scopedService.GetType().GetProperty("TerritoryType", flags);
        if (!IsTerritoryProperty(visible) || visible!.GetMethod == null)
            throw new InvalidOperationException("The client territory reader is unavailable.");
        var service = scopedService;
        var property = visible;
        if (property.SetMethod == null)
        {
            service = scopedService.GetType().GetField("clientStateService", flags)?.GetValue(scopedService)
                ?? throw new InvalidOperationException("The scoped client state has no underlying service.");
            property = service.GetType().GetProperty("TerritoryType", flags);
        }
        if (!IsTerritoryProperty(property) || property!.SetMethod == null)
            throw new InvalidOperationException("The underlying client territory setter is unavailable.");
        var visibleProperty = visible;
        var setterProperty = property;
        return territory =>
        {
            setterProperty.SetValue(service, ConvertTerritory(territory, setterProperty.PropertyType));
            if (!TryReadTerritory(visibleProperty.GetValue(scopedService), out var actual) || actual != territory)
                throw new InvalidOperationException("The scoped client territory did not reflect the update.");
        };
    }

    private static bool IsTerritoryProperty(PropertyInfo? property)
        => property?.PropertyType == typeof(uint) || property?.PropertyType == typeof(ushort);

    private static object ConvertTerritory(uint territory, Type propertyType)
    {
        if (propertyType == typeof(uint))
            return territory;
        if (propertyType == typeof(ushort) && territory <= ushort.MaxValue)
            return (ushort)territory;
        throw new InvalidOperationException("The client territory id does not fit the host territory type.");
    }

    private static bool TryReadTerritory(object? value, out uint territory)
    {
        switch (value)
        {
            case uint unsigned:
                territory = unsigned;
                return true;
            case ushort narrow:
                territory = narrow;
                return true;
            default:
                territory = 0;
                return false;
        }
    }
}
