"use strict";
document.addEventListener("DOMContentLoaded",()=>{
 const toggle=document.getElementById("toggle-sidebar");
 if(localStorage.getItem("accounting-sidebar")==="collapsed"&&innerWidth>700)document.body.classList.add("sidebar-collapsed");
 toggle?.addEventListener("click",()=>{document.body.classList.toggle("sidebar-collapsed");const collapsed=document.body.classList.contains("sidebar-collapsed");toggle.setAttribute("aria-expanded",String(!collapsed));localStorage.setItem("accounting-sidebar",collapsed?"collapsed":"expanded");});
 document.querySelector("main")?.addEventListener("click",()=>{if(innerWidth<=700)document.body.classList.remove("sidebar-collapsed");});
 document.querySelectorAll(".nav-group").forEach(d=>d.addEventListener("toggle",()=>{if(d.open)document.querySelectorAll(".nav-group").forEach(o=>{if(o!==d)o.open=false;});}));
 const company=document.getElementById("scope-company");company?.addEventListener("change",()=>{company.form.querySelector("[name=BranchId]").value="";company.form.requestSubmit();});
 document.getElementById("scope-period")?.addEventListener("change",e=>{if(e.target.value){document.getElementById("scope-from").value=e.target.value;document.getElementById("scope-to").value=e.target.selectedOptions[0].dataset.end;}});
 document.querySelectorAll("form[data-confirm]").forEach(f=>f.addEventListener("submit",e=>{if(!confirm(f.dataset.confirm))e.preventDefault();}));
 document.querySelectorAll(".print-button").forEach(b=>b.addEventListener("click",()=>window.print()));
 const path=location.pathname.toLowerCase();document.querySelectorAll(".nav-item").forEach(a=>{if(new URL(a.href).pathname.toLowerCase()===path)a.classList.add("active");});
 if("serviceWorker"in navigator)navigator.serviceWorker.register("/sw.js").catch(()=>{});
});
