// Uint8Array Blazor передаёт потоком, частями меньше лимита SignalR.
// Пустой массив он передать не может, поэтому вместо него null.
export function readText(textArea) {
    return textArea.value ? new TextEncoder().encode(textArea.value) : null;
}
