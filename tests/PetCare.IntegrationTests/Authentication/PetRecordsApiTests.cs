using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class PetRecordsApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Version = "X-Record-Version";

    [Fact]
    public async Task OwnerCanManagePrivateDocumentsAndVaccinations()
    {
        var owner = IdentityTestData.CreateUser(username: "owner");
        var other = IdentityTestData.CreateUser(username: "other");
        var staff = IdentityTestData.CreateUser(UserRole.Staff);
        using var factory = new IdentityTestApiFactory(owner, other, staff);
        var pet = new Pet { Id = Guid.NewGuid(), OwnerUserId = owner.Id, Name = "QA", Species = "Dog" };
        factory.Pets.Pets.Add(pet);
        using var client = AsUser(factory, owner);
        using var otherClient = AsUser(factory, other);
        using var staffClient = AsUser(factory, staff);
        using var anonymous = factory.CreateClient();
        var vaccines = $"/api/pets/{pet.Id}/vaccinations";
        var documents = $"/api/pets/{pet.Id}/documents";

        using var vaccine = await client.PostAsJsonAsync(vaccines, new { vaccineName = "QA vaccine", administeredOn = "2020-01-02" }, Ct);
        Assert.Equal(HttpStatusCode.Created, vaccine.StatusCode);
        var vaccineId = (await Data(vaccine)).GetProperty("id").GetGuid();
        using var upload = Upload(vaccineId);
        using var created = await client.PostAsync(documents, upload, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = await Data(created);
        var id = data.GetProperty("id").GetGuid();
        var path = $"{documents}/{id}";
        using var raw = await client.GetAsync($"{path}/content", Ct);
        Assert.Equal("attachment", raw.Content.Headers.ContentDisposition?.DispositionType);
        Assert.True(raw.Headers.CacheControl?.NoStore);
        Assert.Equal(Pdf(), await raw.Content.ReadAsByteArrayAsync(Ct));
        using var anonymousRead = await anonymous.GetAsync($"{path}/content", Ct);
        using var staffRead = await staffClient.GetAsync($"{path}/content", Ct);
        using var crossRead = await otherClient.GetAsync($"{path}/content", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staffRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossRead.StatusCode);

        var oldVersion = data.GetProperty("version").GetString()!;
        var edited = await Write(client, HttpMethod.Put, path, oldVersion, new { title = "Renamed", kind = "HealthRecord" });
        using (edited) Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        using var stale = await Write(client, HttpMethod.Delete, path, oldVersion);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var list = await client.GetAsync(documents, Ct);
        var latest = Assert.Single((await Data(list)).EnumerateArray());
        Assert.Equal("Renamed", latest.GetProperty("title").GetString());
        using var deleted = await Write(client, HttpMethod.Delete, path, latest.GetProperty("version").GetString()!);
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using var deletedContent = await client.GetAsync($"{path}/content", Ct);
        Assert.Equal(HttpStatusCode.NotFound, deletedContent.StatusCode);
        pet.DeletedAt = DateTime.UtcNow;
        using var hidden = await client.GetAsync(vaccines, Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task FailedDatastoreWriteDoesNotPublishDocument()
    {
        var owner = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(owner);
        var pet = new Pet { Id = Guid.NewGuid(), OwnerUserId = owner.Id, Name = "QA", Species = "Dog" };
        factory.Pets.Pets.Add(pet);
        factory.PetRecords.FailSave = true;
        using var client = AsUser(factory, owner);
        var path = $"/api/pets/{pet.Id}/documents";
        using var upload = Upload();
        using var failure = await client.PostAsync(path, upload, Ct);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        using var list = await client.GetAsync(path, Ct);
        Assert.Empty((await Data(list)).EnumerateArray());
    }

    private static async Task<JsonElement> Data(HttpResponseMessage result) => (await ApiResponseAssertions.ReadAsync(result)).GetProperty("data");

    private static async Task<HttpResponseMessage> Write(HttpClient client, HttpMethod method, string path, string version, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(Version, version);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, Ct);
    }

    private static HttpClient AsUser(IdentityTestApiFactory factory, User user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.IssueToken(user));
        return client;
    }

    private static MultipartFormDataContent Upload(Guid? vaccination = null)
    {
        var request = new MultipartFormDataContent();
        request.Add(new StringContent("QA certificate"), "title");
        request.Add(new StringContent("VaccinationCertificate"), "kind");
        if (vaccination.HasValue) request.Add(new StringContent(vaccination.ToString()!), "vaccinationId");
        request.Add(new ByteArrayContent(Pdf()), "file", "qa.pdf");
        return request;
    }

    private static byte[] Pdf()
    {
        const string body = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n";
        return Encoding.ASCII.GetBytes(body + $"xref\n0 2\n0000000000 65535 f \n0000000009 00000 n \ntrailer\n<< /Root 1 0 R /Size 2 >>\nstartxref\n{body.Length}\n%%EOF\n");
    }
}
