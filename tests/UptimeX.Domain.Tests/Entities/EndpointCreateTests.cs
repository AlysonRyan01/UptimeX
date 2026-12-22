using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Tests.Entities;

public sealed class EndpointCreateTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithOnlyRequiredFields_AppliesDefaults()
    {
        var result = Endpoint.Create(
            TenantId,
            "  Health Check  ",
            "https://api.exemplo.com/health",
            EndpointHttpMethod.GET,
            null,
            null,
            null,
            null,
            null,
            Now);

        Assert.True(result.IsSuccess);
        var endpoint = result.Value;
        Assert.NotEqual(Guid.Empty, endpoint.Id);
        Assert.Equal(TenantId, endpoint.TenantId);
        Assert.Equal("Health Check", endpoint.Name);
        Assert.Equal("https://api.exemplo.com/health", endpoint.Url);
        Assert.Equal(EndpointHttpMethod.GET, endpoint.HttpMethod);
        Assert.Equal(300, endpoint.IntervalSeconds);
        Assert.Equal(30, endpoint.TimeoutSeconds);
        Assert.Equal([200], endpoint.ExpectedStatusCodes);
        Assert.True(endpoint.IsActive);
        Assert.False(endpoint.IsDeleted);
        Assert.Null(endpoint.DeletedAtUtc);
        Assert.Null(endpoint.GroupId);
        Assert.Equal(Now, endpoint.CreatedAtUtc);
        Assert.Equal(Now, endpoint.UpdatedAtUtc);
    }

    [Fact]
    public void Create_WithCustomValues_PreservesAndNormalizesThem()
    {
        var groupId = Guid.NewGuid();

        var result = Endpoint.Create(
            TenantId,
            "Pagamentos",
            "http://pagamentos.exemplo.com/health",
            EndpointHttpMethod.POST,
            120,
            15,
            [500, 204, 200],
            false,
            groupId,
            Now);

        Assert.True(result.IsSuccess);
        var endpoint = result.Value;
        Assert.Equal(120, endpoint.IntervalSeconds);
        Assert.Equal(15, endpoint.TimeoutSeconds);
        Assert.Equal([200, 204, 500], endpoint.ExpectedStatusCodes);
        Assert.False(endpoint.IsActive);
        Assert.Equal(groupId, endpoint.GroupId);
        Assert.Equal(EndpointHttpMethod.POST, endpoint.HttpMethod);
    }

    [Fact]
    public void Create_AllowsMultipleEndpointsWithSameUrl()
    {
        var first = Endpoint.Create(
            TenantId, "A", "https://same.example.com/health", EndpointHttpMethod.GET,
            null, null, null, null, null, Now);
        var second = Endpoint.Create(
            TenantId, "B", "https://same.example.com/health", EndpointHttpMethod.HEAD,
            null, null, null, null, null, Now);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.Value.Id, second.Value.Id);
    }

    [Theory]
    [InlineData("", "O nome do endpoint é obrigatório.")]
    [InlineData("   ", "O nome do endpoint é obrigatório.")]
    public void Create_InvalidName_ReturnsValidationFailure(string name, string expectedMessage)
    {
        var result = Endpoint.Create(
            TenantId, name, "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, null, null, null, Now);

        AssertFailed(result, "name", expectedMessage);
    }

    [Fact]
    public void Create_NameLongerThan100_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, new string('a', 101), "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, null, null, null, Now);

        AssertFailed(result, "name", "O nome do endpoint deve ter no máximo 100 caracteres.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://api.exemplo.com")]
    [InlineData("/health")]
    [InlineData("https://api exemplo.com")]
    [InlineData("not-a-url")]
    public void Create_InvalidUrl_ReturnsValidationFailure(string url)
    {
        var result = Endpoint.Create(
            TenantId, "API", url, EndpointHttpMethod.GET,
            null, null, null, null, null, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("url", result.Error.Errors.Keys);
    }

    [Fact]
    public void Create_UrlLongerThan2048_ReturnsValidationFailure()
    {
        var url = "https://api.exemplo.com/" + new string('a', 2048);

        var result = Endpoint.Create(
            TenantId, "API", url, EndpointHttpMethod.GET,
            null, null, null, null, null, Now);

        AssertFailed(result, "url", "A URL deve ter no máximo 2048 caracteres.");
    }

    [Fact]
    public void Create_MissingMethod_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", null,
            null, null, null, null, null, Now);

        AssertFailed(result, "method", "O método HTTP informado é inválido.");
    }

    [Theory]
    [InlineData(29)]
    [InlineData(86401)]
    public void Create_IntervalOutOfRange_ReturnsValidationFailure(int interval)
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            interval, null, null, null, null, Now);

        Assert.True(result.IsFailure);
        Assert.Contains("intervalSeconds", result.Error.Errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void Create_TimeoutOutOfRange_ReturnsValidationFailure(int timeout)
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, timeout, null, null, null, Now);

        Assert.True(result.IsFailure);
        Assert.Contains("timeoutSeconds", result.Error.Errors.Keys);
    }

    [Fact]
    public void Create_TimeoutGreaterThanInterval_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            30, 60, null, null, null, Now);

        AssertFailed(
            result,
            "timeoutSeconds",
            "O timeout não pode ser maior que o intervalo de monitoramento.");
    }

    [Theory]
    [InlineData(new[] { 99 })]
    [InlineData(new[] { 600 })]
    [InlineData(new[] { 100, 601 })]
    public void Create_StatusCodeOutOfRange_ReturnsValidationFailure(int[] codes)
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, codes, null, null, Now);

        AssertFailed(
            result,
            "expectedStatusCodes",
            "Os códigos HTTP esperados devem estar entre 100 e 599.");
    }

    [Fact]
    public void Create_EmptyStatusCodes_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, [], null, null, Now);

        AssertFailed(result, "expectedStatusCodes", "Informe ao menos um código HTTP esperado.");
    }

    [Fact]
    public void Create_DuplicateStatusCodes_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, [200, 200], null, null, Now);

        AssertFailed(
            result,
            "expectedStatusCodes",
            "Os códigos HTTP esperados não podem se repetir.");
    }

    [Fact]
    public void Create_MoreThan500StatusCodes_ReturnsValidationFailure()
    {
        var codes = Enumerable.Range(100, 501).ToArray();

        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, codes, null, null, Now);

        AssertFailed(result, "expectedStatusCodes", "Informe no máximo 500 códigos HTTP esperados.");
    }

    [Fact]
    public void Create_EmptyGroupId_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            TenantId, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, null, null, Guid.Empty, Now);

        AssertFailed(result, "groupId", "O grupo informado é inválido.");
    }

    [Fact]
    public void Create_EmptyTenantId_ReturnsValidationFailure()
    {
        var result = Endpoint.Create(
            Guid.Empty, "API", "https://api.exemplo.com", EndpointHttpMethod.GET,
            null, null, null, null, null, Now);

        AssertFailed(result, "tenantId", "O tenant é obrigatório.");
    }

    [Fact]
    public void Create_MultipleInvalidFields_CollectsAllErrorsWithoutThrowing()
    {
        var result = Endpoint.Create(
            Guid.Empty,
            " ",
            "ftp://invalid",
            null,
            10,
            500,
            [99, 99],
            null,
            Guid.Empty,
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("tenantId", result.Error.Errors.Keys);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("url", result.Error.Errors.Keys);
        Assert.Contains("method", result.Error.Errors.Keys);
        Assert.Contains("intervalSeconds", result.Error.Errors.Keys);
        Assert.Contains("timeoutSeconds", result.Error.Errors.Keys);
        Assert.Contains("expectedStatusCodes", result.Error.Errors.Keys);
        Assert.Contains("groupId", result.Error.Errors.Keys);
    }

    private static void AssertFailed(Result<Endpoint> result, string field, string expectedMessage)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.True(result.Error.Errors.ContainsKey(field));
        Assert.Contains(expectedMessage, result.Error.Errors[field]);
    }
}
