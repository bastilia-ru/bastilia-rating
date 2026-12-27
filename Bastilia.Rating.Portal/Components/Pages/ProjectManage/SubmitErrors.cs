using Microsoft.AspNetCore.Components.Forms;

namespace Bastilia.Rating.Portal.Components.Pages.ProjectManage;

/// <summary>
/// Ошибки полей, которые находит обработчик отправки формы: их не проверить атрибутами модели.
/// </summary>
/// <remarks>
/// Ошибка исчезает при правке своего поля и при новой отправке — иначе форма осталась бы невалидной
/// и отправить её снова было бы нельзя.
/// </remarks>
internal sealed class SubmitErrors
{
    private readonly EditContext editContext;
    private readonly ValidationMessageStore messages;

    public SubmitErrors(EditContext editContext)
    {
        this.editContext = editContext;
        messages = new ValidationMessageStore(editContext);
        editContext.OnValidationRequested += (_, _) => messages.Clear();
        editContext.OnFieldChanged += (_, args) =>
        {
            messages.Clear(args.FieldIdentifier);
            editContext.NotifyValidationStateChanged();
        };
    }

    public void Show(string fieldName, IEnumerable<string> errors)
    {
        messages.Add(editContext.Field(fieldName), errors);
        editContext.NotifyValidationStateChanged();
    }
}
