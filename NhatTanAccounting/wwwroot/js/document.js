"use strict";
document.addEventListener("DOMContentLoaded",()=>{
 const table=document.getElementById("entry-table"),body=table.tBodies[0],form=document.getElementById("document-form");
 function index(){[...body.rows].forEach((r,i)=>{r.querySelector(".row-number").textContent=i+1;r.querySelectorAll("input,select").forEach(e=>{e.name=e.name.replace(/Lines\[\d+\]/,`Lines[${i}]`);e.id=e.id.replace(/Lines_\d+__/,`Lines_${i}__`);});});total();}
 // Fixed-point BigInt arithmetic preserves all four decimal places in displayed totals.
 function units(v){const [a,b=""]=String(v||"0").split(".");return BigInt(a||"0")*10000n+BigInt(b.padEnd(4,"0").slice(0,4));}
 function total(){let t=0n;body.querySelectorAll(".amount").forEach(e=>{try{t+=units(e.value);}catch{}});document.getElementById("entry-total").textContent=new Intl.NumberFormat("vi-VN").format(t/10000n)+(t%10000n?","+String(t%10000n).padStart(4,"0"):"");}
 function add(source=null){if(body.rows.length>=500){alert("Tối đa 500 dòng.");return null;}const r=(source||body.rows[0]).cloneNode(true);if(!source)r.querySelectorAll("input").forEach(e=>e.value=e.classList.contains("amount")||e.name.endsWith(".Quantity")?"0":"");body.append(r);index();return r;}
 document.getElementById("add-row")?.addEventListener("click",()=>add()?.querySelector("input")?.focus());
 body.addEventListener("input",total);
 body.addEventListener("click",e=>{const row=e.target.closest("tr");if(e.target.closest(".copy-row"))add(row);if(e.target.closest(".remove-row")){if(body.rows.length>1){row.remove();index();}else alert("Chứng từ cần ít nhất một dòng.");}});
 body.addEventListener("keydown",e=>{if(e.key==="Enter"&&!e.isComposing){e.preventDefault();const row=e.target.closest("tr"),cells=[...row.querySelectorAll("input,select")],col=cells.indexOf(e.target);const next=row.nextElementSibling||add();next?.querySelectorAll("input,select")[col]?.focus();}});
 body.addEventListener("paste",e=>{
  const text=e.clipboardData.getData("text/plain");if(!text.includes("\t"))return;e.preventDefault();
  const start=e.target.closest("tr"),columns=[...start.querySelectorAll("input,select")],offset=columns.indexOf(e.target);let row=start;const errors=[];
  const lines=text.replace(/\r/g,"").trimEnd().split("\n");if(lines.length+body.rows.length>501){alert("Dữ liệu vượt 500 dòng.");return;}
  lines.forEach((line,i)=>{if(!row)return;const controls=[...row.querySelectorAll("input,select")];line.split("\t").forEach((value,j)=>{const c=controls[offset+j];if(!c)return;value=value.trim();if(c.tagName==="SELECT"){const opt=[...c.options].find(o=>o.dataset.code===value||o.text===value||o.value===value);if(opt)c.value=opt.value;else if(value)errors.push(`Dòng ${i+1}: không tìm thấy ${value}`);}else{c.value=c.type==="number"?value.replace(/,/g,""):value;}});if(i<lines.length-1)row=row.nextElementSibling||add();});index();if(errors.length)alert(errors.join("\n"));
 });
 form.addEventListener("submit",()=>index());total();
 const dialog=document.getElementById("quick-dialog"),qform=document.getElementById("quick-form");let target=null;
 document.querySelectorAll(".quick-add").forEach(b=>b.addEventListener("click",()=>{target=b.dataset.target?document.getElementById(b.dataset.target):null;qform.elements.kind.value=b.dataset.kind;document.getElementById("quick-error").textContent="";dialog.showModal();qform.elements.code.focus();}));
 document.getElementById("close-quick").addEventListener("click",()=>dialog.close());
 qform.addEventListener("submit",async e=>{e.preventDefault();const button=qform.querySelector("button");button.disabled=true;try{const response=await fetch(qform.dataset.url,{method:"POST",body:new FormData(qform)});if(!response.ok)throw new Error(await response.text());const item=await response.json();document.querySelectorAll(`select[data-catalog="${item.kind}"],select[data-catalog="Party"]`).forEach(s=>{if(s.dataset.catalog==="Party"&&!["Customer","Supplier","Employee"].includes(item.kind))return;const option=new Option(`${item.code} · ${item.name}`,item.id);option.dataset.code=item.code;s.add(option);if(s===target)s.value=item.id;});qform.elements.code.value="";qform.elements.name.value="";dialog.close();}catch(ex){document.getElementById("quick-error").textContent=ex.message;}finally{button.disabled=false;}});
});
