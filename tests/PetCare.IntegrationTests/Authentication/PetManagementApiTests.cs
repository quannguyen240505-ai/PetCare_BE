using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class PetManagementApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CustomerCanCreateReadUpdateAndSoftDeleteOwnPet()
    {
        var owner = IdentityTestData.CreateUser(UserRole.Customer, "owner");
        using var factory = new IdentityTestApiFactory(owner);
        using var client = AsUser(factory, owner);
        using var created = await client.PostAsJsonAsync("/api/pets", Input(), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = (await ApiResponseAssertions.ReadAsync(created)).GetProperty("data");
        var id = data.GetProperty("id").GetGuid();
        Assert.Equal(owner.Id, data.GetProperty("ownerUserId").GetGuid());
        Assert.Equal("Dog", data.GetProperty("species").GetString());
        Assert.Equal(owner.Id, Assert.Single(factory.Pets.Pets).OwnerUserId);

        using var list = await client.GetAsync("/api/pets", Ct);
        Assert.Single((await ApiResponseAssertions.ReadAsync(list)).GetProperty("data").EnumerateArray());
        using var detail = await client.GetAsync($"/api/pets/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var updated = await client.PutAsJsonAsync($"/api/pets/{id}", Input(name: "Milo", species: "Cat"), Ct);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Milo", factory.Pets.Pets[0].Name);
        Assert.Equal("Cat", factory.Pets.Pets[0].Species);
        using var deleted = await client.DeleteAsync($"/api/pets/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.NotNull(factory.Pets.Pets[0].DeletedAt);
        using var missing = await client.GetAsync($"/api/pets/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task OtherCustomerCannotReadChangeOrDeletePet()
    {
        var owner = IdentityTestData.CreateUser(UserRole.Customer, "owner");
        var other = IdentityTestData.CreateUser(UserRole.Customer, "other");
        using var factory = new IdentityTestApiFactory(owner, other);
        using var ownerClient = AsUser(factory, owner);
        using var created = await ownerClient.PostAsJsonAsync("/api/pets", Input(), Ct);
        var id = (await ApiResponseAssertions.ReadAsync(created)).GetProperty("data").GetProperty("id").GetGuid();
        using var otherClient = AsUser(factory, other);
        using var list = await otherClient.GetAsync("/api/pets", Ct);
        Assert.Empty((await ApiResponseAssertions.ReadAsync(list)).GetProperty("data").EnumerateArray());
        using var get = await otherClient.GetAsync($"/api/pets/{id}", Ct);
        using var update = await otherClient.PutAsJsonAsync($"/api/pets/{id}", Input("Stolen"), Ct);
        using var delete = await otherClient.DeleteAsync($"/api/pets/{id}", Ct);
        Assert.All(new[] { get, update, delete }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal("Luna", factory.Pets.Pets[0].Name);
        Assert.Null(factory.Pets.Pets[0].DeletedAt);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Staff)]
    public async Task InternalRolesCannotUseCustomerPetEndpoints(UserRole role)
    {
        var actor = IdentityTestData.CreateUser(role);
        using var factory = new IdentityTestApiFactory(actor);
        using var client = AsUser(factory, actor);
        using var list = await client.GetAsync("/api/pets", Ct);
        using var create = await client.PostAsJsonAsync("/api/pets", Input(), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Empty(factory.Pets.Pets);
    }

    [Fact]
    public async Task AuthenticationAndValidationAreEnforced()
    {
        var owner = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(owner);
        using var anonymous = factory.CreateClient();
        using var unauthenticated = await anonymous.GetAsync("/api/pets", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using var client = AsUser(factory, owner);
        using var invalidSpecies = await client.PostAsJsonAsync("/api/pets", Input(species: "Unsupported"), Ct);
        using var blankName = await client.PostAsJsonAsync("/api/pets", Input(name: " "), Ct);
        using var futureBirth = await client.PostAsJsonAsync("/api/pets", new
        {
            name = "Luna", species = "Dog", dateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(1))
        }, Ct);
        using var badUrl = await client.PostAsJsonAsync("/api/pets", new
        {
            name = "Luna", species = "Dog", photoUrl = "http://example.test/photo"
        }, Ct);
        Assert.All(new[] { invalidSpecies, blankName, futureBirth, badUrl },
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        Assert.Empty(factory.Pets.Pets);
    }

    [Theory]
    [InlineData("Dog", null)]
    [InlineData("Cat", null)]
    [InlineData("Rabbit", null)]
    [InlineData("Hamster", null)]
    [InlineData("Bird", null)]
    [InlineData("Turtle", null)]
    [InlineData("Other", "  Nhím kiểng  ")]
    public async Task AcceptsSpeciesAndPreservesGramPrecision(string species, string? customSpecies)
    {
        var owner = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(owner);
        using var client = AsUser(factory, owner);
        using var response = await client.PostAsJsonAsync("/api/pets", new { name = "QA", species, customSpecies, weightKg = 0.005m }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var pet = Assert.Single(factory.Pets.Pets);
        Assert.Equal(species, pet.Species);
        Assert.Equal(customSpecies?.Trim(), pet.CustomSpecies);
        Assert.Equal(0.005m, pet.WeightKg);
    }

    [Fact]
    public async Task RejectsMalformedCustomSpeciesAgeAndWeight()
    {
        var owner = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(owner);
        using var client = AsUser(factory, owner);
        object[] invalid =
        [
            new { name = "QA", species = "Other", customSpecies = "  " },
            new { name = "QA", species = "Other", customSpecies = "One\nTwo" },
            new { name = "QA", species = "Cat", customSpecies = "Custom" },
            new { name = "QA", species = "Dog", dateOfBirth = "2020-01-02", estimatedAgeMonths = 1 },
            new { name = "QA", species = "Hamster", weightKg = 0.0001m },
            new { name = "QA", species = "Bird", weightKg = 0.0123m }
        ];
        foreach (var input in invalid)
        {
            using var response = await client.PostAsJsonAsync("/api/pets", input, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Empty(factory.Pets.Pets);
    }

    private static object Input(string name = "Luna", string species = "Dog") =>
        new { name, species, breed = "Mixed", weightKg = 7.25m, dietaryRequirements = "No chicken" };

    private static HttpClient AsUser(IdentityTestApiFactory factory, User user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.IssueToken(user));
        return client;
    }
}
