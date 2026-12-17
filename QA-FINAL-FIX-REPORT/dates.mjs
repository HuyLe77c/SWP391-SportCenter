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
 const download=async()=>{const [f]=await Promise.all([page.waitForEvent('download'),page.getByRole('button',{name:'Xuất CSV'}).click()]);return (await readFile(await f.path(),'utf8')).trim().split(/\r?\n/)}
 await go('manager/dashboard')
 await page.waitForLoadState('networkidle')
 let release
 const hold=new Promise(ok=>{release=ok})
 let ready
 const started=new Promise(ok=>{ready=ok})
 await page.route('**/reports/revenue?*',async r=>{const res=await r.fetch();ready();await hold;await r.fulfill({response:res})},{times:1})
 await page.getByText('3 tháng',{exact:true}).first().click()
 await started
 const [latest]=await Promise.all([page.waitForResponse(r=>r.url().includes('/reports/revenue?')&&r.request().method()==='GET'),page.getByText('6 tháng',{exact:true}).first().click()])
 release()
 await page.waitForLoadState('networkidle')
 const from=new URL(latest.url()).searchParams.get('from')
 assert.ok(from)
 await page.getByText(from,{exact:false}).first().waitFor()
 console.log('slow response ignored',from)
 const date=async(index,day)=>{const input=page.getByPlaceholder('DD/MM/YYYY').nth(index);await input.click();await input.fill(day);await input.press('Enter');await input.press('Tab');await page.waitForTimeout(400);assert.equal(await input.inputValue(),day)}
 await date(0,'01/01/2020')
 await date(1,'02/01/2020')
 await page.waitForLoadState('networkidle')
 await page.getByText('2020-01-01',{exact:false}).first().waitFor().catch(async()=>console.log('dashboard',(await page.locator('body').innerText()).slice(-800)))
 const body=await page.locator('body').innerText()
 console.log(body.split('\n').filter(l=>l.includes('2020')||l.includes('giao dịch')))
 assert.ok(body.includes('0 giao dịch đã thanh toán') && body.includes('2020-01-01'))
 console.log('empty dashboard shows zero')
 await go('payment/transactions')
 await page.waitForLoadState('networkidle')
 const tx=await call('payments')
 const paid=(tx.items??tx).find(t=>t.status==='Succeeded')
 assert.ok(paid.paymentNumber)
 await page.getByPlaceholder('Tìm mã hóa đơn',{exact:false}).fill(paid.paymentNumber)
 await page.getByText('Tất cả trạng thái',{exact:true}).click()
 await page.locator('.ant-select-item-option').filter({hasText:'Đã thanh toán'}).click()
 const day=new Date(paid.paidAt).toLocaleDateString('en-GB',{timeZone:'Asia/Ho_Chi_Minh'})
 console.log('payment date',day);await date(0,day)
 await date(1,day)
 await page.waitForLoadState('networkidle')
 const output=await download()
 assert.equal(output.length,2)
 assert.ok(output[1].includes(paid.paymentNumber)&&output[1].includes('Đã thanh toán'))
 console.log('keyword + paid + date range CSV OK')
}finally{await browser?.close();api.kill();web.httpServer.close()}
