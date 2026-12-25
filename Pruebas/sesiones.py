"""Comprueba cambios de intervalo y reconexiones del servicio sin tocar OBS real."""
import asyncio,json,sys
from pathlib import Path
import websockets

async def run():
    connections=[]
    async def serve(ws):
        connections.append(ws)
        async def send(op,**d):
            await ws.send(json.dumps(dict(op=op,d=d)))
        await send(0,rpcVersion=1)
        await ws.recv()
        await send(2,negotiatedRpcVersion=1)
        for i in range(3):
            req=json.loads(await ws.recv())["d"]
            tipo=req["requestType"]
            data={"GetInputMute":dict(inputMuted=True),"GetRecordStatus":dict(outputActive=True),
                  "GetStreamStatus":dict(outputActive=False)}[tipo]
            await send(7,requestId=req["requestId"],requestType=tipo,requestStatus=dict(result=True),responseData=data)
        await ws.wait_closed()
    async with websockets.serve(serve,"127.0.0.1",0) as server:
        path=Path(sys.argv[1])/"Servicio.dll"
        p=await asyncio.create_subprocess_exec("/usr/bin/dotnet",str(path),stdin=-1,stdout=-1)
        def command(**d):
            p.stdin.write((json.dumps(d)+"\n").encode())
        def activate(i):
            command(op="activar",canal="twitch",fuente="Mic",intervalo=str(5+i),
                    puerto=str(server.sockets[0].getsockname()[1]),chat="0",clave="",
                    ciclo=str(i),cicloObs="1",cicloChat="1",cicloVista=str(i))
        async def wait(active):
            async with asyncio.timeout(12):
                while True:
                    line=await p.stdout.readline()
                    assert line
                    r=json.loads(line)
                    if r["op"]=="obs" and r["rec"]==active:
                        assert r["ciclo"]=="1"
                        if active=="on":assert r["mute"] and r["live"]=="off"
                        return
        try:
            command(op="inicio",sesion="")
            activate(1)
            await wait("on")
            for i in range(2,8):activate(i)
            await asyncio.sleep(.8)
            assert len(connections)==1
            for i in range(2):
                await connections[-1].close()
                await wait("unknown")
                await wait("on")
                assert len(connections)==i+2
            print("OK seis cambios de intervalo y dos reconexiones de OBS")
        finally:
            p.stdin.close()
            await p.wait()
asyncio.run(run())
