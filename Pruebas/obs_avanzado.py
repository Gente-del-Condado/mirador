"""Simula OBS en localhost sin transmitir ni grabar nada."""
import asyncio,json,sys,websockets
from pathlib import Path

async def run():
    async def serve(ws):
        async def send(op,**d):
            await ws.send(json.dumps(dict(op=op,d=d)))
        await send(0,rpcVersion=1)
        await ws.recv()
        await send(2,negotiatedRpcVersion=1)
        for i in range(8):
            req=json.loads(await ws.recv())["d"]
            tipo=req["requestType"]
            data={"GetInputMute":dict(inputMuted=True),
                  "GetRecordStatus":dict(outputActive=True,outputDuration=78000),
                  "GetStreamStatus":dict(outputActive=True,outputDuration=90000,outputBytes=i*50000,outputSkippedFrames=12),
                  "GetCurrentProgramScene":dict(currentProgramSceneName="Juego")}[tipo]
            await send(7,requestId=req["requestId"],requestType=tipo,requestStatus=dict(result=True),responseData=data)
        await send(5,eventType="RecordStateChanged",eventData=dict(outputActive=False,outputState="OBS_WEBSOCKET_OUTPUT_STOPPED",outputError="error"))
        await ws.wait_closed()
    async with websockets.serve(serve,"127.0.0.1",0) as server:
        path=Path(sys.argv[1] if len(sys.argv)>1 else "Linux")/"Servicio.dll"
        p=await asyncio.create_subprocess_exec("/usr/bin/dotnet",str(path),stdin=-1,stdout=-1)
        try:
            for d in [dict(op="inicio",sesion=""),dict(op="activar",canal="twitch",fuente="Mic",intervalo="30",puerto=str(server.sockets[0].getsockname()[1]),chat="0",clave="",extras="escena,tiemporec,tiempolive,tasa,perdidos,avisoaudio,avisorec")]:
                p.stdin.write((json.dumps(d)+"\n").encode())
            async with asyncio.timeout(12):
                while True:
                    r=json.loads(await p.stdout.readline())
                    if r["op"]!="datos":continue
                    text=r["texto"]
                    print(text)
                    if "INTERRUMPIDA" in text:
                        assert "REC " not in text
                        text=prev
                        assert all(x in text for x in ["Juego","00:01:30","kb/s","12 omitidos","MIC SILENCIADO"])
                        return
                    prev=text
                    assert "00:01:18" in text
        finally:
            p.stdin.close()
            await p.wait()
asyncio.run(run())
