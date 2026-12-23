import asyncio, json, websockets, hashlib,base64
def H(s):return base64.b64encode(hashlib.sha256(s.encode()).digest()).decode()
name='Micrófono/Aux'
n=0
async def run(w):
 global n
 n+=1
 async def send(op,**d):await w.send(json.dumps(dict(op=op,d=d)))
 await send(0,rpcVersion=1,authentication=dict(salt="abc",challenge="xyz"))
 d=json.loads(await w.recv())['d']
 assert d['authentication']==H(H('pruebaabc')+'xyz')
 assert d['eventSubscriptions']==(0 if n==1 else 8)
 await send(2,negotiatedRpcVersion=1)
 for i in range(3 if n==1 else 1 if n==2 else 2):
  req=json.loads(await w.recv())['d']
  assert req['requestType'] in ('GetInputList','GetInputMute')
  x=req['requestData'].get('inputName')
  data=dict(inputMuted=n==3) if x else dict(inputs=[dict(inputName=name),dict(inputName='Foto')])
  await send(7,requestId=req['requestId'],requestStatus=dict(result=x!='Foto'),responseData=data)
  if n==2:
   for a,b in [('Otro',True),(name,True),(name,False)]:
    await send(5,eventType="InputMuteStateChanged",eventData=dict(inputName=a,inputMuted=b))
 if n!=2:await w.wait_closed()
async def main():
 async with websockets.serve(run,"127.0.0.1",24455,subprotocols=['obswebsocket.json']):await asyncio.Future()
asyncio.run(main())
