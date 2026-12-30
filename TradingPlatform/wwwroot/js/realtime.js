// One SignalR connection per listener. The browser holds the authentication cookie.
window.realtime = {
    start(hubUrl, eventName, component) {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl(hubUrl)
            .withAutomaticReconnect()
            .configureLogging(signalR.LogLevel.Warning)
            .build();
        let stopped = false;
        // Ne rien retourner : SignalR prendrait la promesse pour un résultat à renvoyer au serveur.
        const notify = payload => {
            if (!stopped) component.invokeMethodAsync('Receive', payload).catch(() => { });
        };

        connection.on(eventName, notify);
        connection.onreconnected(() => notify(null));

        const connect = () => connection.start().catch(() => {
            if (!stopped) setTimeout(connect, 5000);
        });
        connection.onclose(() => { if (!stopped) setTimeout(connect, 5000); });
        connect();

        return {
            stop: () => {
                stopped = true;
                return connection.stop();
            }
        };
    }
};
