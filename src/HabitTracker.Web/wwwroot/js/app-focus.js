export function start(dotNetRef) {
    // Returning to the tab usually fires both visibilitychange and focus; notify .NET once.
    let wasAway = false;

    const markAway = () => {
        wasAway = true;
    };

    const notifyIfBack = () => {
        if (wasAway && document.visibilityState === "visible") {
            wasAway = false;
            dotNetRef.invokeMethodAsync("OnFocusRegained");
        }
    };

    const onVisibilityChange = () => {
        if (document.visibilityState === "hidden") {
            markAway();
        } else {
            notifyIfBack();
        }
    };

    document.addEventListener("visibilitychange", onVisibilityChange);
    window.addEventListener("blur", markAway);
    window.addEventListener("focus", notifyIfBack);

    return {
        stop() {
            document.removeEventListener("visibilitychange", onVisibilityChange);
            window.removeEventListener("blur", markAway);
            window.removeEventListener("focus", notifyIfBack);
        }
    };
}
