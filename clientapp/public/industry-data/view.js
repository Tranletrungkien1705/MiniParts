// The existing catalogue remains local; only the pinned Customs feed uses the typed renderer.
const CUSTOMS_KEY='vn-customs-vehicle-parts',CUSTOMS_SCHEMA='miniapps.customs-vehicle-parts-halfmonth-reference/v1',CUSTOMS_SHA='35908db442eb73e1fa7b4ae5b6080ffe3c48ab3533f811b717236f5836e5e707';
const CUSTOMS_TITLE='Nhập khẩu ô tô và phụ tùng Việt Nam · tham chiếu sơ bộ 2026';
const LABELS=['Kỳ báo cáo','Nhóm hàng theo nguồn','Lượng trong kỳ (chiếc)','Trị giá trong kỳ (USD)','Lượng cộng dồn đến cuối kỳ (chiếc)','Trị giá cộng dồn đến cuối kỳ (USD)','Ngày in nguồn','Trạng thái','Nguồn'];
const form=new Intl.NumberFormat('vi-VN'),dateLabel=s=>s.slice(8,10)+'/'+s.slice(5,7)+'/'+s.slice(0,4);
async function validateCustomsFeed(feed,subtle){
 try{
  if(!feed||feed.schema!==CUSTOMS_SCHEMA||!subtle||typeof subtle.digest!=='function'||!Array.isArray(feed.payload?.sources)||!Array.isArray(feed.payload?.rows)||!Array.isArray(feed.payload?.groups))return null;
  const bytes=new TextEncoder().encode(JSON.stringify(feed));if(bytes.byteLength>40000)return null;
  const digest=Array.from(new Uint8Array(await subtle.digest('SHA-256',bytes)),x=>x.toString(16).padStart(2,'0')).join('');
  return digest===CUSTOMS_SHA?feed.payload:null;
 }catch{return null}
}
function customsCell(cell){
 if(cell[1]==='REPORTED'&&Number.isSafeInteger(cell[0])&&cell[0]>0)return form.format(cell[0]);
 if(cell[0]===null&&cell[1]==='SOURCE_BLANK')return 'Chưa có ô số';
 if(cell[0]===null&&cell[1]==='NOT_REPORTED_QUANTITY')return 'Nguồn chỉ công bố trị giá';
 throw new Error('Unknown Customs cell');
}
function projectCustomsRows(payload,query){
 if(!payload||typeof query!=='string')return [];
 const q=query.trim().toLocaleLowerCase('vi');
 return payload.rows.map(([sid,key,cells])=>{
  const source=payload.sources.find(s=>s.id===sid),group=payload.groups.find(g=>g.key===key);
  if(!source||!group)throw new Error('Unknown Customs identity');
  const period=dateLabel(source.periodStart)+' – '+dateLabel(source.periodEnd),name=group.kind==='REPORTED_SELECTED_SUBGROUP'?group.exactSourceLabel+' (nhóm con chọn lọc)':group.exactSourceLabel;
  const texts=[period,name,...cells.map(customsCell),dateLabel(source.printedDate),'Sơ bộ · toàn quốc','Biểu 014.K, trang 2 ↗'];
  return {texts,href:source.url,sourceId:sid,groupKey:key,cellStates:cells.map(c=>c[1]),periodEnd:source.periodEnd};
 }).filter(row=>!q||row.texts.join(' ').toLocaleLowerCase('vi').includes(q));
}
function startIndustryDataView(doc,load,subtle){
 const $=s=>doc.querySelector(s),menu=$('select'),input=$('input'),info=$('#info'),src=$('#src'),table=$('table');
 const originalSrcLabel=src.textContent;let generation=0;
 const resetLegacy=()=>{table.classList.remove('industry-customs');src.textContent=originalSrcLabel;info.removeAttribute('role')};
 const typedHold=message=>{table.classList.add('industry-customs');table.replaceChildren();src.removeAttribute('href');src.textContent='Nguồn gốc trong từng dòng';info.setAttribute('role','status');info.textContent=message};
 return load('data.json',{cache:'no-store'}).then(r=>r.json()).then(({app,feeds})=>{
  $('h1').textContent=app+' · Dữ liệu ngành';
  for(const [k,v] of Object.entries(feeds))menu.add(new Option(k===CUSTOMS_KEY?CUSTOMS_TITLE:v.title,k));
  async function draw(){
   const turn=++generation,key=menu.value,f=feeds[key];
   if(key===CUSTOMS_KEY||f?.schema!==undefined){
    typedHold('Đang kiểm tra nguồn tham chiếu…');
    const payload=key===CUSTOMS_KEY?await validateCustomsFeed(f,subtle):null;
    if(turn!==generation||menu.value!==key)return;
    if(!payload){typedHold('Chưa xác minh được dữ liệu nguồn. Không hiển thị số liệu.');return}
    try{
     const rows=projectCustomsRows(payload,input.value);
     info.textContent=rows.length+' dòng · Toàn quốc, nhập khẩu, sơ bộ · 3 kỳ lịch sử năm 2026, không phải số liệu mới nhất. Kiểm tra tham chiếu: '+new Date(f.checked).toLocaleString('vi-VN')+'. Ngày in nguồn khác ngày công bố; chưa xác minh ngày công bố. Chỉ tham khảo, chưa xác nhận quyền thu thập tự động.';
     const caption=table.createCaption();caption.textContent='Kỳ báo cáo và số cộng dồn khác nhau. Nhóm con là các nhóm được chọn, không cộng vào tổng hoặc suy ra phần còn lại. Không phải giá bán, tồn kho, mã HS, xuất xứ hoặc thuế.';
     const head=table.createTHead().insertRow();
     for(const label of LABELS){const th=doc.createElement('th');th.scope='col';th.textContent=label;head.append(th)}
     const body=table.createTBody();for(const row of rows){const tr=body.insertRow();tr.dataset.sourceId=row.sourceId;tr.dataset.groupKey=row.groupKey;
      for(let i=0;i<row.texts.length;i++){const td=tr.insertCell();td.dataset.label=LABELS[i];if(i===8){const a=doc.createElement('a');a.href=row.href;a.target='_blank';a.rel='noopener noreferrer';a.textContent=row.texts[i];td.append(a)}else{td.textContent=row.texts[i];if(i>=2&&i<=5)td.dataset.cellState=row.cellStates[i-2]}}
     }
     if(!rows.length){const td=body.insertRow().insertCell();td.colSpan=LABELS.length;td.className='customs-empty';td.textContent='Không có dòng phù hợp trong nguồn này. Không suy ra số 0.'}
    }catch{typedHold('Nguồn chưa đủ thông tin để hiển thị. Không suy ra số liệu.')}
    return
   }
   resetLegacy();
   const rows=f.rows.filter(r=>r.join(' ').toLowerCase().includes(input.value.toLowerCase()));
   src.href=f.url;
   info.textContent=(f.stale?'Lỗi đồng bộ · dùng bản trước · ':'')+rows.length+' dòng · Kiểm tra lần cuối '+new Date(f.checked).toLocaleString('vi-VN')+' · Chỉ tham khảo';
   table.replaceChildren();
   for(const row of rows){const tr=table.insertRow();for(const x of row)tr.insertCell().textContent=x}
  }
  menu.onchange=()=>{input.value='';draw()};input.oninput=draw;return draw();
 }).catch(()=>{info.textContent='Không tải được dữ liệu.'});
}
if(typeof module==='object'&&module.exports)module.exports={validateCustomsFeed,projectCustomsRows,customsCell,startIndustryDataView};
else startIndustryDataView(document,fetch,globalThis.crypto?.subtle);
