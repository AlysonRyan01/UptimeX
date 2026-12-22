using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Tests.Entities;

public sealed class EndpointGroupTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_NormalizesNameAndDescription()
    {
        var result = EndpointGroup.Create(TenantId, "  Produção  ", "  APIs de produção  ", Now);

        Assert.True(result.IsSuccess);
        var group = result.Value;
        Assert.NotEqual(Guid.Empty, group.Id);
        Assert.Equal(TenantId, group.TenantId);
        Assert.Equal("Produção", group.Name);
        Assert.Equal("PRODUÇÃO", group.NormalizedName);
        Assert.Equal("APIs de produção", group.Description);
        Assert.Equal(Now, group.CreatedAtUtc);
        Assert.Equal(Now, group.UpdatedAtUtc);
    }

    [Fact]
    public void Create_EmptyDescription_StoresNull()
    {
        var result = EndpointGroup.Create(TenantId, "Produção", "   ", Now);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Description);
    }

    [Fact]
    public void Create_NullDescription_StoresNull()
    {
        var result = EndpointGroup.Create(TenantId, "Produção", null, Now);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyName_ReturnsValidationFailure(string name)
    {
        var result = EndpointGroup.Create(TenantId, name, null, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("O nome do grupo é obrigatório.", result.Error.Errors["name"]);
    }

    [Fact]
    public void Create_NameLongerThan80_ReturnsValidationFailure()
    {
        var result = EndpointGroup.Create(TenantId, new string('a', 81), null, Now);

        Assert.True(result.IsFailure);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("O nome do grupo deve ter no máximo 80 caracteres.", result.Error.Errors["name"]);
    }

    [Fact]
    public void Create_DescriptionLongerThan255_ReturnsValidationFailure()
    {
        var result = EndpointGroup.Create(TenantId, "Produção", new string('d', 256), Now);

        Assert.True(result.IsFailure);
        Assert.Contains("description", result.Error.Errors.Keys);
        Assert.Contains("A descrição deve ter no máximo 255 caracteres.", result.Error.Errors["description"]);
    }

    [Fact]
    public void Create_EmptyTenant_ReturnsValidationFailure()
    {
        var result = EndpointGroup.Create(Guid.Empty, "Produção", null, Now);

        Assert.True(result.IsFailure);
        Assert.Contains("tenantId", result.Error.Errors.Keys);
    }

    [Fact]
    public void Update_ValidValues_NormalizesAndUpdatesTimestamp()
    {
        var group = EndpointGroup.Create(TenantId, "Produção", "desc", Now).Value;
        var updatedAt = Now.AddHours(1);

        var result = group.Update("  Homologação  ", "  APIs de teste  ", updatedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal("Homologação", group.Name);
        Assert.Equal("HOMOLOGAÇÃO", group.NormalizedName);
        Assert.Equal("APIs de teste", group.Description);
        Assert.Equal(Now, group.CreatedAtUtc);
        Assert.Equal(updatedAt, group.UpdatedAtUtc);
    }

    [Fact]
    public void Update_InvalidValues_ReturnsFailureAndPreservesState()
    {
        var group = EndpointGroup.Create(TenantId, "Produção", "desc", Now).Value;

        var result = group.Update("   ", new string('d', 256), Now.AddHours(1));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("description", result.Error.Errors.Keys);
        Assert.Equal("Produção", group.Name);
        Assert.Equal("PRODUÇÃO", group.NormalizedName);
        Assert.Equal("desc", group.Description);
        Assert.Equal(Now, group.UpdatedAtUtc);
    }

    [Fact]
    public void Update_EmptyDescription_NormalizesToNull()
    {
        var group = EndpointGroup.Create(TenantId, "Produção", "desc", Now).Value;

        var result = group.Update("Produção", "   ", Now.AddHours(1));

        Assert.True(result.IsSuccess);
        Assert.Null(group.Description);
    }
}
