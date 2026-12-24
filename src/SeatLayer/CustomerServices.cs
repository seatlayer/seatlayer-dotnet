namespace SeatLayer;

/// <summary>The customer to sign in to your ticket site.</summary>
public sealed class CustomerHandoffCreateRequest
{
    /// <summary>The customer's confirmed email address.</summary>
    public required string Email { get; set; }

    /// <summary>Their name, kept for a new customer or one with no name yet.</summary>
    public string? Name { get; set; }

    /// <summary>Your own id for the person, up to 64 characters.</summary>
    public string? MemberId { get; set; }

    /// <summary>Page of the ticket site to land on. Defaults to <c>/</c>.</summary>
    public string? ReturnPath { get; set; }

    /// <summary>Which of your ticket-site addresses to use. Defaults to your own domain.</summary>
    public string? Host { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("email", Email), ("name", Name), ("memberId", MemberId), ("returnPath", ReturnPath),
            ("host", Host));
}

/// <summary>The customer to sign out, named by <c>MemberId</c> or by <c>Email</c>.</summary>
public sealed class CustomerHandoffRevokeRequest
{
    /// <summary>Your own id for the person.</summary>
    public string? MemberId { get; set; }

    /// <summary>The customer's email address.</summary>
    public string? Email { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("memberId", MemberId), ("email", Email));
}

/// <summary>Signs customers in to your ticket site from your own website, and out again.</summary>
public sealed class CustomersService
{
    private readonly SeatLayerClient _client;

    internal CustomersService(SeatLayerClient client) => _client = client;

    /// <summary>
    /// Makes a one-use link that signs a customer in to your ticket site. Send only an email
    /// address your own site has confirmed. The link works once, for 60 seconds. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateCustomerHandoffAsync(
        CustomerHandoffCreateRequest request, CancellationToken cancellationToken = default)
        => _client.PostAsync("/v1/customer-handoffs", request.ToBody(), null, cancellationToken);

    /// <summary>
    /// Signs a customer out of your ticket site and ends their unused links. Name the customer by
    /// <c>MemberId</c> or by <c>Email</c>. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> RevokeCustomerHandoffsAsync(
        CustomerHandoffRevokeRequest request, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            "/v1/customer-handoffs/revoke", request.ToBody(), null, cancellationToken);
}
