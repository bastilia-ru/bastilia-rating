using Bastilia.Rating.Portal.Components.Pages.ProjectManage;
using Microsoft.AspNetCore.Components.Forms;

namespace Bastilia.Rating.Tests;

public class SubmitErrorsTests
{
    private readonly EditContext editContext = new(new Model());

    [Fact]
    public void Show_ErrorAttachedToField()
    {
        new SubmitErrors(editContext).Show(nameof(Model.Users), ["не найден"]);

        editContext.GetValidationMessages(editContext.Field(nameof(Model.Users))).ShouldBe(["не найден"]);
    }

    [Fact]
    public async Task NextSubmit_NotBlockedByPreviousError()
    {
        new SubmitErrors(editContext).Show(nameof(Model.Users), ["не найден"]);

        (await editContext.ValidateAsync()).ShouldBeTrue();
    }

    [Fact]
    public void FieldChanged_OnlyItsErrorCleared()
    {
        var errors = new SubmitErrors(editContext);
        errors.Show(nameof(Model.Users), ["не найден"]);
        errors.Show(nameof(Model.Template), ["удалён"]);

        editContext.NotifyFieldChanged(editContext.Field(nameof(Model.Users)));

        editContext.GetValidationMessages().ShouldBe(["удалён"]);
    }

    private class Model
    {
        public string Users { get; set; } = "";
        public string Template { get; set; } = "";
    }
}
