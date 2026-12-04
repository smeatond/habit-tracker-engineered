export function start(dotNetRef) {
    const notify = () => {
        if (document.visibilityState === "visible") {
            dotNetRef.invokeMethodAsync("OnFocusRegained");
        }
    };

    document.addEventListener("visibilitychange", notify);
    window.addEventListener("focus", notify);

    return {
        stop() {
            document.removeEventListener("visibilitychange", notify);
            window.removeEventListener("focus", notify);
        }
    };
}
