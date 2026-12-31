using HousingHub.Model.Enums;
using HousingHub.Service.Dtos.PropertyAddress;

namespace HousingHub.Service.Dtos.Property;

public record UpdatePropertyDto(
    Guid Id,
    string? Title,
    string? Description,
    PropertyType? PropertyType,
    decimal? Price,
    PropertyAvailability? Availability,
    PropertyLeaseType? PropertyLeaseType,
    PropertyFeature? Features,
    string? ContactPersonName,
    string? ContactPersonEmail,
    string? ContactPersonPhoneNumber,
    UpdatePropertyAddressDto? PropertyAddress,
    double? Latitude,
    double? Longitude,
    int? Bedrooms = null,
    int? Bathrooms = null,

    /// <summary>
    /// The most of a candidate's income this owner will let rent take, as a
    /// percentage. Null leaves it at the platform default.
    /// </summary>
    int? MaxRentToIncomePercent = null);
