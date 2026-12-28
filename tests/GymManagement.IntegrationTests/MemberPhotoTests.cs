using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Members;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace GymManagement.IntegrationTests;

internal static class SamplePhotos
{
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 5, 6];
    public static readonly byte[] Webp = [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBP"u8, 7];
}

public class MemberPhotoTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public MemberPhotoTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Uploaded_photo_can_be_retrieved_and_is_reported_in_details_and_list()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = (await CreateMemberAsync(_admin)).Member;

        Assert.False((await DetailsAsync(_admin, member.Id)).HasPhoto);
        Assert.False((await ListItemAsync(member)).HasPhoto);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(PhotoUrl(member.Id))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await UploadAsync(_admin, member.Id, SamplePhotos.Jpeg, "image/jpeg")).StatusCode);

        Assert.True((await DetailsAsync(_admin, member.Id)).HasPhoto);
        Assert.True((await ListItemAsync(member)).HasPhoto);
        await AssertPhotoAsync(member.Id, SamplePhotos.Jpeg, "image/jpeg");
    }

    [Fact]
    public async Task Replacing_a_photo_removes_the_previous_file()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = (await CreateMemberAsync(_admin)).Member;

        (await UploadAsync(_admin, member.Id, SamplePhotos.Jpeg, "image/jpeg")).EnsureSuccessStatusCode();
        (await UploadAsync(_admin, member.Id, SamplePhotos.Png, "image/png")).EnsureSuccessStatusCode();

        await AssertPhotoAsync(member.Id, SamplePhotos.Png, "image/png");
        Assert.Equal([$"{member.Id:N}.png"], Directory.GetFiles(_factory.PhotoFolder, $"{member.Id:N}*").Select(Path.GetFileName));
    }

    [Fact]
    public async Task Missing_file_returns_not_found_without_affecting_the_member()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = (await CreateMemberAsync(_admin)).Member;
        (await UploadAsync(_admin, member.Id, SamplePhotos.Webp, "image/webp")).EnsureSuccessStatusCode();
        File.Delete(Path.Combine(_factory.PhotoFolder, $"{member.Id:N}.webp"));

        var photo = await _admin.GetAsync(PhotoUrl(member.Id));
        var body = await photo.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, photo.StatusCode);
        Assert.Contains("No photo is available for this member.", body);
        Assert.DoesNotContain(".webp", body);
        Assert.DoesNotContain("gym-test-photos", body);

        Assert.Equal(member.FullName, (await DetailsAsync(_admin, member.Id)).FullName);
    }

    [Fact]
    public async Task Unknown_member_returns_not_found()
    {
        await AdminAuthTests.LoginAsync(_admin);

        var details = await _admin.GetAsync($"/api/v1/members/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Contains("The member was not found.", await details.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(PhotoUrl(Guid.NewGuid()))).StatusCode);
    }

    [Fact]
    public async Task Corrupt_or_unsupported_upload_is_rejected_and_keeps_the_current_photo()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = (await CreateMemberAsync(_admin)).Member;
        (await UploadAsync(_admin, member.Id, SamplePhotos.Jpeg, "image/jpeg")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(_admin, member.Id, "not an image"u8.ToArray(), "image/jpeg")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(_admin, member.Id, SamplePhotos.Png, "image/webp")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(_admin, member.Id, "GIF89a"u8.ToArray(), "image/gif")).StatusCode);

        await AssertPhotoAsync(member.Id, SamplePhotos.Jpeg, "image/jpeg");
    }

    [Fact]
    public async Task Photos_are_available_to_admins_only()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var created = await CreateMemberAsync(_admin);
        var url = PhotoUrl(created.Member.Id);
        (await UploadAsync(_admin, created.Member.Id, SamplePhotos.Jpeg, "image/jpeg")).EnsureSuccessStatusCode();

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/members/{created.Member.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(anonymous, created.Member.Id, SamplePhotos.Png, "image/png")).StatusCode);

        var device = _factory.CreateClient(new() { HandleCookies = true });
        (await device.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = created.Member.MobileNumber,
            Pin = created.InitialPin,
            DeviceName = "Photo phone"
        })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Unusable_photo_storage_does_not_break_member_details()
    {
        var blocker = Path.GetTempFileName();
        try
        {
            // A folder cannot be created underneath a file.
            await using var factory = _factory.WithWebHostBuilder(builder =>
                builder.UseSetting("MemberPhotos:StoragePath", Path.Combine(blocker, "photos")));
            var client = factory.CreateClient(new() { HandleCookies = true });
            await AdminAuthTests.LoginAsync(client);
            var member = (await CreateMemberAsync(client)).Member;

            var upload = await UploadAsync(client, member.Id, SamplePhotos.Jpeg, "image/jpeg");
            Assert.Equal(HttpStatusCode.InternalServerError, upload.StatusCode);
            Assert.DoesNotContain(Path.GetFileName(blocker), await upload.Content.ReadAsStringAsync());
            Assert.False((await DetailsAsync(client, member.Id)).HasPhoto);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    [Fact]
    public async Task Server_failure_is_reported_as_a_server_error()
    {
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IMemberService>(_ => throw new InvalidOperationException("internal detail"))));
        var client = factory.CreateClient(new() { HandleCookies = true });
        await AdminAuthTests.LoginAsync(client);

        var response = await client.GetAsync($"/api/v1/members/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("internal detail", await response.Content.ReadAsStringAsync());
    }

    private static string PhotoUrl(Guid memberId) => $"/api/v1/members/{memberId}/photo";

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid memberId, byte[] content, string contentType)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { file, "file", "photo" } };
        return await client.PostAsync(PhotoUrl(memberId), form);
    }

    private async Task AssertPhotoAsync(Guid memberId, byte[] content, string contentType)
    {
        var response = await _admin.GetAsync(PhotoUrl(memberId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
    }

    private static async Task<MemberDetailsResponse> DetailsAsync(HttpClient client, Guid memberId) =>
        (await client.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{memberId}", JsonOptions))!;

    private async Task<MemberListItemResponse> ListItemAsync(MemberDetailsResponse member)
    {
        var page = await _admin.GetFromJsonAsync<PagedResult<MemberListItemResponse>>($"/api/v1/members?search={member.MobileNumber}", JsonOptions);
        return page!.Items.Single(x => x.Id == member.Id);
    }

    private static async Task<MemberCreatedResponse> CreateMemberAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "Photo Member",
            MobileNumber = $"9{Random.Shared.NextInt64(100_000_000, 999_999_999)}",
            JoiningDate = new DateOnly(2026, 1, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
    }
}

public sealed class MemberPhotoStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gym-photo-store-").FullName;
    private readonly Guid _memberId = Guid.NewGuid();

    private string AppFolder => Path.Combine(_root, "app");
    private string DefaultFolder => Path.Combine(AppFolder, "App_Data", "member-photos");

    [Fact]
    public async Task Default_folder_is_used_without_configuration()
    {
        var name = await CreateStore(null).SaveAsync(_memberId, new MemoryStream(SamplePhotos.Jpeg), "image/jpeg", default);

        Assert.True(File.Exists(Path.Combine(DefaultFolder, name)));
    }

    [Fact]
    public async Task Relative_path_resolves_from_the_application_folder()
    {
        var name = await CreateStore("../data/photos").SaveAsync(_memberId, new MemoryStream(SamplePhotos.Jpeg), "image/jpeg", default);

        Assert.Equal($"{_memberId:N}.jpg", name);
        Assert.True(File.Exists(Path.Combine(_root, "data", "photos", name)));
        Assert.False(Directory.Exists(DefaultFolder));
    }

    [Fact]
    public async Task Photos_from_before_configuration_stay_readable_until_replaced()
    {
        var oldName = await CreateStore(null).SaveAsync(_memberId, new MemoryStream(SamplePhotos.Jpeg), "image/jpeg", default);
        var store = CreateStore("../data/photos");

        Assert.Equal(SamplePhotos.Jpeg, Read(store, oldName));

        var newName = await store.SaveAsync(_memberId, new MemoryStream(SamplePhotos.Png), "image/png", default);
        store.DeleteReplaced(_memberId, newName);

        Assert.Equal(SamplePhotos.Png, Read(store, newName));
        Assert.Empty(Directory.GetFiles(DefaultFolder));
    }

    [Fact]
    public async Task Stored_value_cannot_reach_files_outside_the_photo_folders()
    {
        var store = CreateStore(null);
        await store.SaveAsync(_memberId, new MemoryStream(SamplePhotos.Jpeg), "image/jpeg", default);
        File.WriteAllText(Path.Combine(AppFolder, "appsettings.json"), "secret");

        Assert.Null(store.Open("../../appsettings.json"));
        Assert.Null(store.Open(Path.Combine(AppFolder, "appsettings.json")));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private MemberPhotoStore CreateStore(string? storagePath)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [MemberPhotoStore.StoragePathKey] = storagePath })
            .Build();
        return new MemberPhotoStore(new AppEnvironment(AppFolder), configuration, NullLogger<MemberPhotoStore>.Instance);
    }

    private static byte[] Read(MemberPhotoStore store, string name)
    {
        using var content = store.Open(name)!.Value.Content;
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        return buffer.ToArray();
    }

    private sealed class AppEnvironment(string contentRoot) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "GymManagement.API";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
