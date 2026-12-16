// Explicit, source-attributed import. Never downloads from a web request/startup.
const fs=require('node:fs');
const path=require('node:path');
const {chromium}=require(process.env.WEBSITE_PLAYWRIGHT_PACKAGE||'playwright');
const root=path.resolve(__dirname,'../..');
const manifest=JSON.parse(fs.readFileSync(path.join(__dirname,'about-photo-sources.json'),'utf8'));
const folder=path.join(root,'src/NhatTanWebsite.Web/wwwroot/images/properties');
const out=path.join(root,'artifacts/hospitality-about');
fs.mkdirSync(folder,{recursive:true});fs.mkdirSync(out,{recursive:true});
const results=[];
(async()=>{
  const browser=await chromium.launch({channel:'msedge',headless:true});
  try{
    const context=await browser.newContext();
    for(let index=0;index<manifest.length;index+=4)await Promise.all(manifest.slice(index,index+4).map(async photo=>{
      if(!/^[a-z0-9-]+\.jpg$/.test(photo.file))throw Error('Invalid output filename');
      const target=path.join(folder,photo.file);
      const jpeg=bytes=>bytes.length>=3&&bytes[0]===255&&bytes[1]===216&&bytes[2]===255;
      if(fs.existsSync(target)&&jpeg(fs.readFileSync(target))){results.push({...photo,status:'already-local'});console.log('Already local: '+photo.name);return;}
      const page=await context.newPage();
      try{
        const response=await page.goto(photo.url,{timeout:12000,waitUntil:'domcontentloaded'});
        if(!response||!response.ok())throw Error('HTTP '+response?.status());
        const bytes=await response.body();
        if(!jpeg(bytes)||bytes.length>10*1024*1024)throw Error('Response is not a valid JPEG under 10 MB');
        fs.writeFileSync(target,bytes);
        results.push({...photo,status:'downloaded',bytes:bytes.length});
        console.log('Downloaded: '+photo.name+' ('+bytes.length+' bytes)');
      }catch(error){results.push({...photo,status:'unavailable',error:error.message});console.error('Unavailable: '+photo.name+' — '+error.message.split('\n')[0]);}
      finally{await page.close();}
    }));
  }finally{await browser.close();}
  fs.writeFileSync(path.join(out,'photo-import-results.json'),JSON.stringify(results,null,2));
  if(results.some(result=>result.status==='unavailable'))process.exitCode=1;
})().catch(error=>{console.error(error.message);process.exitCode=1;});
