// Some browsers cancel the download if the object URL is revoked straight after the click.
const RevokeDelayMs = 1000;

export function downloadJson(fileName, contents) {
    const url = URL.createObjectURL(new Blob([contents], { type: "application/json" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), RevokeDelayMs);
}
