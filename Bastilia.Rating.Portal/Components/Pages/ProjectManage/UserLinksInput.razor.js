// Больше SignalR может не принять: лимит сообщения 32 КБ, до 3 байт на символ, а текст поля Blazor присылает дважды.
const maxPasteLength = 5000;

export function handleListPaste(root, component) {
    const inputs = () => [...root.querySelectorAll('input:not([type=hidden])')];

    root.addEventListener('paste', async event => {
        const input = event.target;
        const text = event.clipboardData.getData('text');
        if (text.length > maxPasteLength) {
            event.preventDefault();
            await component.invokeMethodAsync('RejectPaste');
            return;
        }

        const lines = split(text);
        // Одну строку браузер вставит сам.
        if (lines.length < 2) {
            return;
        }
        event.preventDefault();

        // Выделенное заменяется, а остаток строки не склеивается со вставленным.
        const before = input.value.slice(0, input.selectionStart);
        const after = input.value.slice(input.selectionEnd);
        await component.invokeMethodAsync('PasteRows', inputs().indexOf(input), [...split(before), ...lines, ...split(after)]);
        inputs().at(-1)?.focus();
    });
}

function split(text) {
    return text.split(/[\r\n]+/).map(line => line.trim()).filter(line => line);
}
