import test from 'node:test'
import assert from 'node:assert/strict'
import {readFileSync,existsSync} from 'node:fs'
import {execFileSync} from 'node:child_process'
import {fileURLToPath} from 'node:url'
import {command,register} from '../pro/index.js'

function mock({ready=Promise.resolve(),followed=true,previewOnce=false}={}){
  const tools=new Map(),events=[]
  let dispose,handler,launches=0,pane
  const hooks={}
  const ctx={on:(event,fn)=>{hooks[event]=fn},commands:{register:c=>{handler=c.handler}},tools:{register:x=>tools.set(x.name,x)},effect:init=>{dispose=init()}}
  register(ctx,clear=>{
    launches++
    pane={activity:(...args)=>events.push(args),ready,close(){clear(this)},async request(op,data){events.push([op,data]);return {ok:true,followed}}}
    return pane
  },previewOnce)
  const create=id=>({session:{id}})
  const cmd=(rawInput='',session='one')=>handler({agent:create(session),rawInput})
  const run=(name,args={},session='one',signal=new AbortController().signal)=>tools.get('vdp_'+name).execute(args,{agent:create(session),signal})
  const step=(id='one',source='user',kind='enter',signal)=>hooks['agent/pre-step']({agent:create(id),signal},
    async()=>({kind,messages:[{source:{kind:source}}]}))
  const idle=(id='one')=>hooks['agent/status']({agent:create(id),status:'idle'})
  return {step,idle,close:()=>pane.close(),observe:hooks['tools/execute'],count:()=>launches,events,cmd,run,dispose,tools}
}
test('manual startup and isolation, model status checks do not open windows',async()=>{
  const f=mock()
  assert.equal(f.tools.size,7)
  assert.equal((await f.run('status')).connected,false)
  await assert.rejects(f.run('folder',{action:'list'}))
  assert.equal(f.count(),0)
  assert.equal((await f.cmd()).kind,'success')
  assert.equal((await f.cmd('show','two')).kind,'error')
  assert.equal((await f.cmd('pause','two')).kind,'error')
  await assert.rejects(f.run('status',{},'two'))
  await assert.rejects(f.run('office',{path:'a.docx',text:'a'},'two'))
  assert.equal(f.events.length,0)
  await f.cmd(' pause')
  assert.deepEqual(f.events,[['pause',{}]])
  f.dispose()
  assert.equal((await f.run('status')).connected,false)
})
test('explicit capabilities only',()=>{
  for(const action of ['delete','launch','sendkeys','cmd','grant','connect','explorer.exe'])assert.throws(()=>command('folder',{action}))
  assert.throws(()=>command('press',{control:'window-handle'}))
  assert.deepEqual(command('press',{control:'04a9846af528',action:'connect'}),['press',{control:'04a9846af528'}])
  assert.deepEqual(command('controls',{app:'anything'}),['controls',{}])
  assert.deepEqual(command('office',{path:'文稿/报告.docx',text:'正文',action:'grant'}),['office',{path:'文稿/报告.docx',text:'正文'}])
})
test('relative paths stay within the user-selected directory',()=>{
  for(const path of ['..','../x','D:/x','//server/share','\\temp','a:b','foo//bar','x/aux.txt','x/con','foo/.. /bar','a.','a<','com1.txt','x\0'])assert.throws(()=>command('read',{path}))
  assert.deepEqual(command('folder',{action:'list'}),['list',{path:''}])
  assert.deepEqual(command('folder',{path:'数据',action:'mkdir'}),['mkdir',{path:'数据'}])
})
test('only plain documents can be created',()=>{
  for(const path of ['a.docm','x.xlsm','x.vbs','x.exe','x.txt','a.pptm','foo.docx.zip'])assert.throws(()=>command('office',{path,text:'a'}))
  for(const path of ['a.ps1','x.cmd','x.xlsx','link.lnk'])assert.throws(()=>command('write',{path,text:'a'}))
  for(const path of ['a.docx','x.xlsx','x.pptx'])assert.equal(command('office',{path,text:'a'})[1].path,path)
  assert.throws(()=>command('write',{path:'a.md',text:'a'.repeat(60001)}))
})
test('aborted calls are not delivered',async()=>{
  const f=mock();await f.cmd()
  await assert.rejects(f.run('read',{path:'abc.txt'},'one',AbortSignal.abort()))
  assert.equal(f.events.length,0)
})
test('DSH manifest excludes legacy helpers and host',()=>{
  const p=JSON.parse(readFileSync(new URL('../package.json',import.meta.url)))
  assert.equal(p.main,'./pro/index.js')
  assert.ok(p.private)
  assert.equal(p.files.some(path=>/^(tools|client\.js|index\.js|\*)/.test(path)),false)
  assert.ok(readFileSync(new URL('../cordis.patch.yml',import.meta.url),'utf8').includes('name: '+p.name))
})
test('syntax-check archived JS if present without running it',()=>{
  for(const file of ['index.js','client.js']){
    const path=fileURLToPath(new URL('../'+file,import.meta.url))
    if(existsSync(path))execFileSync(process.execPath,['--check',path],{windowsHide:true})
  }
})

test('view commands reuse the same owner and never grant access',async()=>{
  const f=mock()
  await f.cmd('mini')
  await f.cmd('expand')
  await f.cmd('mini')
  assert.equal((await f.cmd('mini','two')).kind,'error')
  assert.equal(f.count(),1)
  assert.deepEqual(f.events,[['expand',{}],['mini',{}]])
})
test('observer is scoped, excludes payloads, preserves success, errors and cancellation',async()=>{
  const f=mock(),exec={name:'read',agent:{session:{id:'one'}},args:{text:'secret'}}
  const value={content:'private'}
  await f.observe(exec,()=>value)
  await f.cmd()
  await f.observe({...exec,agent:{session:{id:'two'}}},()=>value)
  await f.observe({...exec,name:'vdp_read'},()=>value)
  assert.equal(f.events.length,0)
  assert.equal(await f.observe(exec,()=>value),value)
  await assert.rejects(f.observe(exec,()=>{throw Error('test')}),/test/)
  await f.observe(exec,()=>({isError:true}))
  await f.observe({...exec,signal:AbortSignal.abort()},()=>value)
  assert.deepEqual(f.events,[['1','read','start'],['1','read','done'],['2','read','start'],['2','read','failed'],
    ['3','read','start'],['3','read','failed'],['4','read','start'],['4','read','cancelled']])
})

test('accepted user turns open one preview without commands, closing lasts until next turn',async()=>{
  const f=mock()
  await f.step('one','notice')
  await f.step('one','user','reject')
  await f.step('one','user','enter',AbortSignal.abort())
  assert.equal(f.count(),0)
  await f.step()
  await f.step()
  assert.equal(f.count(),1)
  const exec={agent:{session:{id:'one'}},name:'read'}
  await f.observe(exec,()=>({}))
  assert.deepEqual(f.events.slice(-2),[['1','read','start'],['1','read','done']])
  f.close()
  await f.step('one','tool')
  await f.observe(exec,()=>({}))
  assert.equal(f.count(),1)
  await f.step()
  assert.equal(f.count(),2)
  f.dispose()
  await f.step()
  assert.equal(f.count(),2)
})
test('startup neither delays a short tool nor drops its events',async()=>{
  let release
  const f=mock({ready:new Promise(resolve=>{release=resolve})})
  await f.step()
  assert.equal(await f.observe({agent:{session:{id:'one'}},name:'read'},()=>42),42)
  f.idle()
  assert.deepEqual(f.events,[])
  release()
  await new Promise(resolve=>setImmediate(resolve))
  assert.deepEqual(f.events,[['','','turn'],['1','read','start'],['1','read','done'],['','','idle']])
})
test('startup failure leaves the user turn and tool result intact',async()=>{
  const f=mock({ready:Promise.reject(Error('no host'))})
  assert.equal((await f.step()).kind,'enter')
  assert.equal(await f.observe({agent:{session:{id:'one'}},name:'read'},()=>42),42)
  assert.equal((await f.run('status')).connected,false)
})
test('follow only after idle and host approval, never move a connected workspace',async()=>{
  for(const followed of [true,false]){
    const f=mock({followed})
    await f.step()
    await f.step('two')
    assert.equal(f.events.some(([op])=>op==='follow'),false)
    f.idle()
    await f.step('two')
    await new Promise(resolve=>setImmediate(resolve))
    assert.equal(f.events.filter(([op])=>op==='follow').length,1)
    assert.equal((await f.cmd('status','two')).kind,followed?'success':'error')
    assert.equal((await f.cmd('status','one')).kind,followed?'error':'success')
    assert.equal(f.count(),1)
  }
})

test('only verified control IDs can request movement',()=>{
  const control='04a9846af528'
  assert.deepEqual(command('press',{control,mode:'move',x:0,y:1}),['press',{control,mode:'move'}])
  assert.throws(()=>command('press',{control,mode:'drag'}))
  assert.throws(()=>command('press',{control:[control]}))
})

test('a one-time connection check is claimed only by the first user turn',async()=>{
  const f=mock({previewOnce:true})
  assert.equal(f.count(),1)
  await assert.rejects(f.run('controls'),/其他对话/)
  await f.step('first')
  assert.ok((await f.run('status',{},'first')).ok)
  assert.equal(f.count(),1)
  await assert.rejects(f.run('status',{},'second'),/其他对话/)
  f.dispose()
})

test('park is user-only, never starts a window, and stays scoped to its owner',async()=>{
  const f=mock()
  await f.cmd('park')
  assert.equal(f.count(),0)
  await f.cmd('show')
  assert.equal((await f.cmd('park','two')).kind,'error')
  await f.cmd('park')
  assert.deepEqual(f.events,[['park',{}]])
  assert.throws(()=>command('park',{}))
  f.dispose()
})
