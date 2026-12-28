// node cdp.js <port> "<expression>": evaluates it in the map page over the DevTools protocol.
(async () => {
    const [port, expression] = process.argv.slice(2);
    const targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
    const socket = new WebSocket(targets.find(t => t.type === "page").webSocketDebuggerUrl);
    await new Promise(resolve => socket.onopen = resolve);
    socket.onmessage = event => {
        const message = JSON.parse(event.data);
        if (message.id !== 1) return;
        console.log(JSON.stringify(message.result.result.value ?? message.result));
        socket.close();
    };
    socket.send(JSON.stringify({ id: 1, method: "Runtime.evaluate", params: { expression, returnByValue: true, awaitPromise: true } }));
})();
