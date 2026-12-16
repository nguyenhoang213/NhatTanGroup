(() => {
    'use strict';
    const palette=['#dc2626','#16a34a','#3b82f6','#f59e0b','#8b5cf6','#94a3b8','#ec4899'];
    const number=new Intl.NumberFormat('vi-VN',{maximumFractionDigits:2});
    const empty={id:'workEmpty',afterDraw(chart,args,options){if(chart.data.datasets.some(d=>d.data.some(v=>v!==null && v!==undefined && (v>0 || options.zeroIsData && v===0))))return;const {ctx,chartArea:a}=chart;if(!a)return;ctx.save();ctx.fillStyle='#64748b';ctx.font='12px Arial';ctx.textAlign='center';ctx.fillText('Không có dữ liệu', (a.left+a.right)/2,(a.top+a.bottom)/2);ctx.restore();}};
    const center={id:'workCenter',afterDraw(chart){const total=chart.data.datasets[0].data.reduce((a,b)=>a+(b||0),0);if(!total)return;const {ctx,chartArea:a}=chart;if(!a)return;ctx.save();ctx.fillStyle='#17243a';ctx.font='700 26px Arial';ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillText(number.format(total),(a.left+a.right)/2,(a.top+a.bottom)/2);ctx.restore();}};
    function draw(canvas,type,labels,datasets,click,{percent=false,stacked=false,maximum=null,zeroIsData=false,samples=[]}={}){
        const horizontal=type==='horizontal',doughnut=type==='doughnut';
        const options={responsive:true,maintainAspectRatio:false,animation:false,locale:'vi-VN',cutout:'70%',interaction:{mode:'nearest',intersect:true},
            plugins:{workEmpty:{zeroIsData},legend:{display:!doughnut,position:'bottom',labels:{font:{family:'Arial',size:11},boxWidth:10,usePointStyle:true}},tooltip:{callbacks:{label(c){const value=typeof c.parsed==='number'?c.parsed:horizontal?c.parsed.x:c.parsed.y;return c.dataset.label+': '+(value==null?'—':number.format(value))+(percent?'%':'')+(samples[c.dataIndex]!=null?' (n='+samples[c.dataIndex]+')':'');}}}},
            onClick(event,elements){if(elements.length && click)click(elements[0].index,elements[0].datasetIndex);},onHover(event,elements){if(event.native?.target)event.native.target.style.cursor=elements.length?'pointer':'default';}};
        if(!doughnut){options.indexAxis=horizontal?'y':'x';options.scales={x:{stacked,grid:{display:!horizontal,color:'#f1f5f9'},ticks:{font:{family:'Arial',size:10}}},y:{stacked,beginAtZero:true,grid:{display:horizontal,color:'#f1f5f9'},ticks:{font:{family:'Arial',size:10}}}};const scale=horizontal?options.scales.x:options.scales.y;if(maximum!=null)scale.max=maximum;if(percent){scale.max=100;scale.ticks.callback=v=>v+'%';}}
        if(doughnut)datasets=datasets.map(d=>({...d,backgroundColor:Array.isArray(d.backgroundColor)?d.backgroundColor:labels.map((_,i)=>palette[i%palette.length]),borderColor:'#fff',borderWidth:3}));
        canvas.setAttribute('aria-label',labels.map((label,i)=>label+': '+datasets.map(d=>d.label+' '+(d.data[i]==null?'—':number.format(d.data[i]))).join(', ')).join('; '));
        return new Chart(canvas,{type:horizontal?'bar':type,data:{labels,datasets},options,plugins:[...(doughnut?[center]:[]),empty]});
    }
    window.WorkCharts={draw,palette};
})();
