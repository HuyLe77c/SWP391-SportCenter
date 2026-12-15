import {pathToFileURL} from 'node:url'
import {readFile} from 'node:fs/promises'
import {strict as assert} from 'node:assert'
const {chromium}=await import(pathToFileURL(resolve(process.env.TEMP,'sportfix-browser/node_modules/playwright-core/index.mjs')))
let browser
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
 browser=await chromium.launch({channel:'chrome',headless:true})
 const page=await browser.newPage({acceptDownloads:true})
 page.setDefaultTimeout(13000)
 page.on('pageerror',e=>console.log('UI ERROR',e.message.slice(0,140)))
 await page.route('**/*',route=>['http://localhost:5173','http://localhost:5184'].includes(new URL(route.request().url()).origin)?route.continue():route.abort())
 page.on('response',r=>{if(r.status()>=400) console.log('HTTP',r.status(),new URL(r.url()).pathname.split('/').slice(0,4).join('/'))})
 const go=path=>page.goto('http://localhost:5173/'+path)
 await go('login')
 await page.locator('input[placeholder="name@sporthub.vn"]').fill(login)
 await page.locator('input[type=password]').fill(password)
 await page.locator('button[type=submit]').click()
 await page.waitForURL('**/manager/**')
 console.log('login OK')
 const csv=async()=>{
 const [file]=await Promise.all([page.waitForEvent('download'),page.getByText('Xuất CSV',{exact:true}).first().click()])
 return (await readFile(await file.path(),'utf8')).trim().split(/\r?\n/)
 }
 await go('manager/users')
 await page.locator('tr.ant-table-row').first().waitFor()
 const rows=await csv()
 console.log('Members CSV',rows.filter(r=>r.includes('QA Member ')).length)
 assert.equal(rows.filter(r=>r.includes('QA Member ')).length,112)
 await page.getByPlaceholder('Tìm theo họ tên',{exact:false}).fill('QA Member 12')
 await page.getByText('QA Member 12',{exact:true}).first().waitFor()
 assert.equal((await csv()).filter(r=>r.includes('QA Member ')).length,1); console.log('search OK')
 await go('manager/audit-logs')
 await page.locator('tr.ant-table-row').first().waitFor()
 const audit=await csv()
 console.log('Audit CSV',audit.length-1)
 assert.ok(audit.length>101)
 await go('manager/users')
 await page.locator('tr.ant-table-row').first().waitFor()
 await page.getByPlaceholder('Tìm theo họ tên',{exact:false}).fill('QA Member 28')
 await page.getByText('Sửa',{exact:true}).first().click()
 await page.getByPlaceholder('VD: Giảm cân',{exact:false}).fill('QA UI')
 await page.locator('.ant-modal .ant-select').last().click()
 await page.locator('.ant-select-item-option').filter({hasText:'QA '}).first().click()
 const rev=async()=> (await call('reports/revenue')).collectedAmount
 const before=await rev()
 await page.getByText('Lưu thay đổi',{exact:true}).click()
 const input=page.getByLabel('Tiền thực nhận',{exact:true})
 await input.waitFor()
 assert.equal(await rev(),before)
 console.log('profile save no payment OK')
 await input.fill('1')
 const button=page.getByRole('button',{name:'Xác nhận số tiền đã nhận'})
 assert.ok(await button.isDisabled())
 await input.fill('150000')
 await button.click()
 await input.waitFor({state:'hidden'})
 assert.equal(await rev(),before+150000)
 console.log('explicit payment OK')
 await page.reload()
 await page.locator('tr.ant-table-row').first().waitFor()
 assert.equal(await rev(),before+150000)
 console.log('reload OK')
}finally{await browser?.close();api.kill();web.httpServer.close()}
