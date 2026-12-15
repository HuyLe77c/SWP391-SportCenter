import {spawn} from 'node:child_process'
import {randomUUID} from 'node:crypto'
import {preview} from '../FE/node_modules/vite/dist/node/index.js'
import {resolve} from 'node:path'
const login='qa'+randomUUID()+'@example.test', password=randomUUID()+'Qa!'
const db=process.env.SPORTFIX_QA_DB
if (!/^SportsCenterQA_Fix_[a-z0-9]+$/.test(db)) throw Error('SPORTFIX_QA_DB must name a dedicated local QA database')
const env={...process.env,ASPNETCORE_ENVIRONMENT:'Production',ASPNETCORE_URLS:'http://localhost:5184',ConnectionStrings__SportsCenterManagement:'Server=localhost;Database='+db+';Integrated Security=true;TrustServerCertificate=true',Jwt__SigningKey:randomUUID()+randomUUID(),Seed__Enabled:'true',Seed__AdminEmail:login,Seed__AdminPassword:password,HttpsRedirection__Enabled:'false',Ai__Enabled:'false',SePay__Enabled:'false',Email__MailjetApiKey:'',Email__MailjetSecretKey:'',Smtp__Host:'',Email__Provider:'Logging',Mailjet__ApiKey:'',Mailjet__SecretKey:''}
const web=await preview({root:resolve('FE'),configFile:false,preview:{host:'localhost',port:5173,strictPort:true}})
const api=spawn('dotnet',['bin/Debug/net10.0/SportsCenterManagement.Api.dll'],{cwd:resolve('BE/src/SportsCenterManagement.Api'),env,windowsHide:true})
let token
async function call(path,body,key=randomUUID(),quiet=false){
 const r=await fetch('http://localhost:5184/api/v1/'+path,{headers:{Origin:'http://localhost:5173','Content-Type':'application/json','Idempotency-Key':key,...(token?{Authorization:'Bearer '+token}:{})},method:body?'POST':'GET',body:JSON.stringify(body)})
 const json=await r.json().catch(()=>({})), d=json.data??json
 if(!quiet||!r.ok)console.log(path.split('?')[0],r.status,json.code??'',d.status??'',d.amount??'',d.items?.length??d.length??'',json.meta?.totalCount??d.totalCount??'',path==='auth/login'?r.headers.get('access-control-allow-origin'):'')
 return d
}
try{
 await new Promise((ok,fail)=>{
 const timer=setTimeout(()=>fail(Error('Startup timeout')),30000)
 api.stdout.on('data',s=>{if(String(s).includes('Now listening')){clearTimeout(timer);ok()}})
 api.stderr.on('data',s=>console.log(String(s).split('\n')[0].slice(0,160)))
 api.once('exit',()=>{clearTimeout(timer);fail(Error('API exit'))})
 })
 token=(await call('auth/login',{login,password})).accessToken
 if(!token) throw Error('Login failed')
 const base=String(Math.floor(Math.random()*900000)+100000)
 const makeMember=i=>({fullName:'QA Member '+i,phoneNumber:'0'+base+String(i).padStart(3,'0')})
 const m=await call('members',makeMember(1))
 if(!m.memberId)throw Error('Create member failed')
 await call('members',makeMember(1))
 await call('members',{fullName:' ',phoneNumber:''})
 for(let i=2;i<=112;i++)if(!(await call('members',makeMember(i),randomUUID(),true)).memberId)break
 for(const path of ['members','audit-logs'])for(const p of [1,2])await call(path+'?page='+p+'&pageSize=100')
 const newPlan={name:'QA '+base,price:150000,durationValue:1,durationUnit:'Month',priority:1,benefits:[{type:'GroupClass',isUnlimited:false,weeklyLimit:1}]}
 await call('plans',{...newPlan,priority:0})
 const a=await call('plans',newPlan)
 if(!a.planId)throw Error('Plan failed')
 const {build}=await import('../FE/node_modules/esbuild/lib/main.js')
 const {createRequire}=await import('node:module')
 globalThis.localStorage={getItem:k=>k==='sporthub_access_token'?token:null}
 const stub={
 'react':"export const useState=f=>typeof f==='function'?[globalThis.state??f(),g=>{globalThis.state=typeof g==='function'?g(globalThis.state??f()):g}]:[f,()=>{}],useRef=current=>({current}),useCallback=f=>f,createContext=()=>({}),useEffect=()=>{},useContext=()=>{}",
 '@/contexts/AuthContext':"export const useAuth=()=>({user:{userId:'qa'},isAuthenticated:true,role:globalThis.role}),mapFeRoleToBackend=x=>x,mapBackendRoleToFe=x=>x==='CenterManager'?'Manager':x",
 '@/utils/notify':"export const notify={warning:console.log,error:console.log,success:console.log}"
 }
 const result=await build({entryPoints:['FE/src/contexts/DataContext.jsx'],platform:'node',bundle:true,write:false,format:'cjs',jsxFactory:'qaElement',alias:{'@':resolve('FE/src')},define:{'import.meta.env':'{}'},plugins:[{name:'qa',setup(b){
 b.onResolve({filter:/.*/},a=>stub[a.path]?{path:a.path,namespace:'qa'}:undefined)
 b.onLoad({filter:/.*/,namespace:'qa'},a=>({contents:stub[a.path]}))
 }}]})
 globalThis.qaElement=(_,props)=>props.value
 const mod={exports:{}}
 new Function('require','module','exports',result.outputFiles[0].text)(createRequire(import.meta.url),mod,mod.exports)
 const render=()=>mod.exports.DataProvider({})
 globalThis.role='Manager'
 await render().refreshFromApi()
 const data=render()
 console.log('Manager members',data.users.filter(u=>u.role==='Member').length,'audit',data.auditLogs.length,'plans',data.packages.length)
 const member=data.users.find(u=>u.role==='Member'&&!u.membershipPlanId&&u.status==='Active')
 const plan=data.packages[0]
 if(!member)throw Error('No member')
 const revenue=async()=>{const r=await call('reports/revenue');console.log('Revenue',r.collectedAmount,r.succeededCount)}
 await revenue()
 const edit=await data.saveUser({...member,goal:'QA edit'},'QA')
 console.log('Profile only',edit.ok,edit.warning)
 await revenue()
 const saved=await render().saveUser({...member,goal:'QA edit',membershipPlanId:plan.id,membershipPackage:plan.name},'QA')
 console.log('Profile with plan, no amount',saved.ok,saved.warning)
 await revenue()
 const request={memberId:member.memberId,planId:plan.id,receivedAmount:plan.price,key:randomUUID()}
 console.log('Collection errors', render().collectionErrors)
 for(const body of [{...request,receivedAmount:1,key:randomUUID()},request,request]){
   const r=await render().saveMembershipAtCounter(body)
   console.log('Counter',r.ok,r.status??'',r.code??'')
   await revenue()
 }
 const memberships=await call('memberships?memberId='+member.memberId)
 console.log('Membership count',(memberships.items??memberships).length)
 const report=await call('reports/members')
 console.log('Reported members',report.totalMembers)
 await call('members?page=1&pageSize=100')
 await call('audit-logs?page=1&pageSize=100')
 await call('memberships')
 console.log('Manager after',render().users.filter(u=>u.role==='Member').length,render().auditLogs.length)
}finally{api.kill();web.httpServer.close()}
