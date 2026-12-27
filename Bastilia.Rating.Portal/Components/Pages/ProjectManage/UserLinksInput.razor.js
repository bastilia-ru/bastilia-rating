export function handleListPaste(root, component) {
    root.addEventListener('paste', event => {
        const lines = event.clipboardData.getData('text').split(/[\r\n]+/).map(line => line.trim()).filter(line => line);
        // Одну строку браузер вставит сам.
        if (lines.length > 1) {
            event.preventDefault();
            component.invokeMethodAsync('AddPasted', lines);
        }
    });
}
