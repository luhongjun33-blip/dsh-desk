import assert from 'node:assert/strict'
import {pathToFileURL} from 'node:url'
import {join} from 'node:path'
import {copyFileSync,mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs'
import {tmpdir} from 'node:os'
const entry=process.env.DSH_TEST_ENTRY?pathToFileURL(process.env.DSH_TEST_ENTRY):new URL('../pro/index.js',import.meta.url)
const manifest=JSON.parse(readFileSync(new URL('../package.json',entry),'utf8'))
const dir=process.env.DSH_ASAR
if(!dir)throw Error('Set DSH_ASAR to app.asar, then run this script with the desktop Electron Node runtime.')
const load=n=>import(pathToFileURL(join(dir,'dsh','node_modules','@deepseek-ai',n,'lib','index.js')))
// Direct Cordis registration alone bypasses the Desktop startup version check.
const boot=await load('dsh-app-boot')
const version=boot.getDshRuntimeVersion()
assert.equal(boot.evaluatePluginCompatibility(manifest),undefined)
for(const target of ['0.3.0-rc.1','0.3.0','0.4.0-rc.2','0.4.0'])
  assert.equal(boot.evaluatePluginCompatibility(manifest,{},target),undefined,target)
for(const target of ['0.2.2','0.5.0-rc.1'])
  assert.ok(boot.evaluatePluginCompatibility(manifest,{},target),target)
// Let the real loader resolve an isolated profile with no version exemptions.
const profile=mkdtempSync(join(tmpdir(),'dsh-vdp-profile-'))
try{
  const folder=join(profile,'node_modules',manifest.name)
  mkdirSync(folder,{recursive:true})
  writeFileSync(join(profile,'package.json'),JSON.stringify({dsh:{profile:{bundles:[manifest.name]}}}))
  writeFileSync(join(folder,'package.json'),JSON.stringify(manifest))
  copyFileSync(new URL('../cordis.patch.yml',entry),join(folder,'cordis.patch.yml'))
  const loaded=boot.loadProfileDirectory('dsh',profile,join(dir,'dsh','package.json'),{userLayer:false})
  assert.deepEqual(loaded.skippedBundles,[])
  assert.equal(loaded.layers[0].packageName,manifest.name)
  assert.ok(loaded.layers[0].patches.length)
}finally{rmSync(profile,{recursive:true,force:true})}
console.log('DSH',version,'loads',manifest.name,manifest.version)
const {default:plugin,register}=await import(entry)
const {WindowBridge}=await import(new URL('./bridge.js',entry))
const {Context}=await load('cordis')
const c=new Context()
c.provide('systemPrompt',{tools:()=>()=>{}})
for(const name of ['dsh-commands','dsh-tools','dsh-tool-registry-native']){
  const m=await load(name);await c.plugin(m.default||m,{})
}
const f=await c.plugin({...plugin,apply(ctx){register(ctx,closed=>new WindowBridge(closed,false))}})
try{
  const agent={session:{id:'desk-validation'}}
  const cmd=c.get('commands').find(agent,'vdp')
  const list=c.get('tools').getAll()
  assert.equal(list.length,7)
  console.log('registered',cmd.name,...list.map(t=>t.name))
  const call=rawInput=>cmd.handler({agent,rawInput,signal:new AbortController().signal})
  assert.match((await call(' status')).text,/未打开/)
  const execute=name=>c.get('tools').execute({
    agent,signal:new AbortController().signal,calls:[{id:'probe',name,arguments:'{}'}]
  })
  const check=await execute('vdp_status')
  assert.ok(!check.results[0].result.isError,JSON.stringify(check))
  assert.match(check.results[0].result.content[0].text,/"connected":false/)
  if(process.argv.includes('--window')){
    const step=agent=>c.waterfall('agent/pre-step',{agent,signal:new AbortController().signal},
      async()=>({kind:'enter',messages:[{source:{kind:'user'}}]}))
    await step(agent)
    const current=await c.get('tools').get('vdp_status').execute({},{agent})
    assert.equal(current.connected,false)
    assert.equal(current.mini,true)
    assert.match((await call('expand')).text,/大窗/)
    assert.match((await call('mini')).text,/小窗/)
    const status=()=>c.get('tools').get('vdp_status').execute({},{agent})
    const probe=await c.plugin({name:'activity-probe',inject:['tools'],apply(ctx){
      ctx.tools.register({
        name:'preview_probe',host:'independent',description:'Offline activity check',
        parameters:{type:'object',properties:{},additionalProperties:false},
        output:{schema:{type:'object',additionalProperties:true},render:()=>[{type:'text',text:'ok'}]},
        async execute(){
          assert.equal((await status()).activeTools,1)
          return {}
        }
      })
    }})
    try{
      const batch=await execute('preview_probe')
      assert.equal(batch.results[0].result.content[0].text,'ok')
    }finally{await probe.dispose()}
    assert.equal((await status()).activeTools,0)
    console.log('mini, expand and tool events verified')
    assert.equal(current.control,'user')
    await assert.rejects(c.get('tools').get('vdp_folder').execute({action:'list'},{agent}),/子桌面/)
    assert.match((await call(' pause')).text,/手动控制/)
    console.log('unconnected controls denied')
    c.emit('agent/status',{agent,status:'idle'})
    const second={session:{id:'second'}}
    await step(second)
    const agentStatus=()=>c.get('tools').get('vdp_status').execute({},{agent:second})
    for(let i=0;i<40;i++){
      try{await agentStatus();break}catch{await new Promise(resolve=>setTimeout(resolve,50))}
    }
    assert.equal((await agentStatus()).connected,false)
    await assert.rejects(status(),/其他对话/)
    console.log('automatic opening and idle conversation switch verified')
  }
} finally {
  await f.dispose()
  assert.equal(c.get('tools').getAll().length,0)
  assert.equal(c.get('commands').list().length,0)
  console.log('disposed')
}
