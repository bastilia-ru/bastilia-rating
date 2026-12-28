// Uint8Array Blazor передаёт потоком, частями меньше лимита SignalR.
// Пустой поток он не принимает, поэтому в конце лишний символ: его отбрасывает LongTextInput.ReadText.
export function readText(textArea) {
    return new TextEncoder().encode(textArea.value + '\n');
}
