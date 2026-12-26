namespace Methi.Services.Ordering.Baskets;

/// <summary>Where the customer last had food delivered, to fill in the next checkout.</summary>
public class CustomerDetails
{
    public required string CustomerId { get; init; }
    public required string AddressLine { get; set; }
    public required string City { get; set; }
    public required string Pincode { get; set; }
    public required string Phone { get; set; }
}
