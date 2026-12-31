import React,{useEffect,useRef,useState} from 'react';
import {identityFilters,uniqueSelected,sameIdentityOwner,readPartIdentity,recordedIdentityText} from './partIdentityModel.mjs';
import './partIdentityPane.css';
export {identityFilters};

const idle={kind:'idle'};
function liveOwner() {
  try {
    if(document.hidden||window.location.pathname!=='/master/parts')return null;
    return {route:window.location.pathname+window.location.search+window.location.hash,
      credential:localStorage.getItem('miniparts_apikey')||'demo-parts'};
  }catch{return null;}
}
export function usePartIdentityWorkspace(filters,items) {
  const current=useRef({filters,items}); current.current={filters,items};
  const alive=useRef(true),listEpoch=useRef(0),readEpoch=useRef(0),receipt=useRef(null),pendingList=useRef(null);
  const controller=useRef(null),opener=useRef(null),pane=useRef(null),operation=useRef(null);
  const [listReady,setListReady]=useState(false),[snapshot,setSnapshot]=useState(idle);
  function cancelRead() {
    readEpoch.current++; controller.current?.abort(); controller.current=null; operation.current=null;
    if(alive.current)setSnapshot(idle);
  }
  function invalidate() {
    listEpoch.current++; pendingList.current=null; receipt.current=null; cancelRead();
    if(alive.current)setListReady(false);
  }
  function currentReceipt() {
    const value=receipt.current;
    return value&&value.generation===listEpoch.current&&value.filters===current.current.filters&&
      value.items===current.current.items&&sameIdentityOwner(value.owner,liveOwner())?value:null;
  }
  function beginList(requestFilters) {
    invalidate();
    const ticket={generation:listEpoch.current,filters:requestFilters,owner:liveOwner()};
    pendingList.current=ticket;
    return ticket;
  }
  function finishList(ticket,rows) {
    if(!alive.current||ticket!==pendingList.current||ticket.generation!==listEpoch.current||
      ticket.filters!==current.current.filters||!Array.isArray(rows)||!sameIdentityOwner(ticket.owner,liveOwner()))return;
    pendingList.current=null;receipt.current={...ticket,items:rows};setListReady(true);
  }
  useEffect(()=>{
    alive.current=true;
    const check=()=>{
      const scope=receipt.current||pendingList.current;
      if(scope&&!sameIdentityOwner(scope.owner,liveOwner()))invalidate();
    };
    const hidden=()=>{if(document.hidden)invalidate();};
    const events=['vina:auth-changed','storage','pagehide','popstate','hashchange'];
    events.forEach(name=>window.addEventListener(name,invalidate));
    document.addEventListener('visibilitychange',hidden);
    const timer=setInterval(check,500);
    return ()=>{
      alive.current=false;clearInterval(timer);events.forEach(name=>window.removeEventListener(name,invalidate));
      document.removeEventListener('visibilitychange',hidden);
      listEpoch.current++;readEpoch.current++;pendingList.current=null;receipt.current=null;operation.current=null;
      controller.current?.abort();controller.current=null;
    };
  },[]);
  const canOpen=row=>!!(listReady&&currentReceipt()&&uniqueSelected(row,items));
  function focusPane() {
    requestAnimationFrame(()=>{
      if(!pane.current?.isConnected||!currentReceipt())return;
      pane.current.focus({preventScroll:true});
      pane.current.scrollIntoView({block:'nearest',behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'auto':'smooth'});
    });
  }
  async function open(row,button) {
    const source=currentReceipt(),selected=source&&uniqueSelected(row,source.items);
    if(!selected||!source)return;
    if(operation.current?.source===source&&operation.current?.selected.id===selected.id&&operation.current?.selected.sku===selected.sku){
      focusPane();return;
    }
    cancelRead();
    opener.current=button;const epoch=readEpoch.current;const abort=new AbortController();controller.current=abort;
    const active={source,selected,epoch};operation.current=active;
    setSnapshot({kind:'loading',selected,sourceGeneration:source.generation,epoch});focusPane();
    const result=await readPartIdentity(selected,source.owner.credential,abort.signal);
    if(!alive.current||abort.signal.aborted||readEpoch.current!==epoch||operation.current!==active||currentReceipt()!==source)return;
    controller.current=null;operation.current=null;
    setSnapshot({...result,selected,sourceGeneration:source.generation,epoch});
  }
  function close() {
    cancelRead();
    const button=opener.current;opener.current=null;
    requestAnimationFrame(()=>{if(button?.isConnected&&currentReceipt()){button.focus({preventScroll:true});button.scrollIntoView({block:'nearest',behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'auto':'smooth'});}});
  }
  const ready=!!(listReady&&currentReceipt());
  const view=ready&&snapshot.sourceGeneration===currentReceipt()?.generation&&snapshot.epoch===readEpoch.current?snapshot:idle;
  return {beginList,finishList,invalidate,canOpen,open,close,ready,view,pane};
}
const labels=[['oemCode','Mã OEM'],['category','Nhóm đã ghi'],['unit','Đơn vị'],['warehouseCode','Mã kho đã ghi'],['locationBin','Vị trí kệ đã ghi'],
  ['compatibleModels','Dòng xe tham chiếu đã ghi'],['supersededBySku','Mã thay thế tham chiếu đã ghi']];
const messages={missing:'Không tìm thấy hồ sơ đúng mã và bản ghi đã chọn. Lọc lại danh sách nếu dữ liệu đã thay đổi.',
  held:'Chưa xác minh được đúng hồ sơ hoặc quyền đọc hiện tại. Không dùng dữ liệu cũ.',
  error:'Không tải được hồ sơ. Chọn lại mã để thử đọc một lần nữa.'};
export function PartIdentityPane({workspace}) {
  const {view,ready,close,pane}=workspace;
  const chosen=view.selected;
  return <section className="parts-id-pane" ref={pane} tabIndex={-1} aria-labelledby="parts-id-title" id="parts-identity-pane" data-state={view.kind}>
    <header><div><p className="parts-id-eyebrow">Danh mục phụ tùng · Chỉ đọc</p><h2 id="parts-id-title">Hồ sơ định danh SKU{chosen?' · '+chosen.sku:''}</h2></div>
      {chosen&&<button type="button" className="parts-id-control" onClick={close}>Đóng hồ sơ</button>}</header>
    {view.kind==='idle'?<p className="parts-id-state">{ready?'Chọn “Xem hồ sơ mã” tại dòng cần đối chiếu.':'Lọc dữ liệu để có danh sách hiện tại trước khi xem hồ sơ.'}</p>:
      view.kind==='loading'?<p className="parts-id-state" role="status" aria-live="polite">Đang đọc hồ sơ đúng mã đã chọn…</p>:
      view.kind==='ready'?<div aria-live="polite" className="parts-id-detail">
        <div className="parts-id-record"><p>Mã đã ghi</p><strong>{view.data.sku}</strong><h3>{recordedIdentityText(view.data.name)}</h3></div>
        <dl>{labels.map(([k,label])=><div key={k}><dt>{label}</dt><dd>{recordedIdentityText(view.data[k])}</dd></div>)}</dl>
        <p className="parts-id-caption">Thông tin danh mục đã lưu, không xác nhận tồn kho thực tế, giá hoặc khả năng lắp tương thích.</p>
      </div>:<p className="parts-id-state" role="alert">{messages[view.kind]||messages.held}</p>}
  </section>;
}
