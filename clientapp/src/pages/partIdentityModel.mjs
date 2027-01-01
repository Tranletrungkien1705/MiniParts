// Exact read-only metadata for a selected native catalog row. No prices, quantity, or fitment inference.
export const PROJECTION='part-identity-workspace-v1';
const positiveId=value=>Number.isSafeInteger(value)&&value>0;
const canonical=value=>typeof value==='string'&&value.length>0&&value.length<=200&&value===value.trim()&&value===value.toUpperCase()&&value!=='.'&&value!=='..'&&!/[\/\\?#%\u0000-\u001f\u007f-\u009f]/u.test(value);
export const identityFilters=(q,category,warehouse,lowOnly)=>JSON.stringify([q,category,warehouse,lowOnly]);
export function rowIdentity(row) {
  if(!row||!positiveId(row.id)||!canonical(row.sku)) return null;
  try {encodeURIComponent(row.sku)} catch {return null;}
  return {id:row.id,sku:row.sku};
}
export function identityPath(row) {
  const value=rowIdentity(row);
  return value ? '/api/parts/'+encodeURIComponent(value.sku)+'?projection='+PROJECTION+'&expectedId='+value.id : null;
}
export function uniqueSelected(row,items) {
  const selected=rowIdentity(row);
  if(!selected||!Array.isArray(items)||!items.includes(row)) return null;
  const matches=items.filter(item=>item?.id===selected.id||
    (typeof item?.sku==='string'&&item.sku.trim().toUpperCase()===selected.sku));
  return matches.length===1&&matches[0]===row?selected:null;
}
// Exact actor fields supplied by MiniParts' native /api/auth/session. Never infer from email or API key alone.
const actorText=value=>typeof value==='string'&&value.trim().length>0;
export function identitySessionActor(session) {
  if(session?.authenticated!==true||session?.checked!==true||session?.revoked===true||
    !actorText(session.userId)||!actorText(session.tenant)||!Array.isArray(session.roles)||!session.roles.every(actorText))return null;
  return JSON.stringify([session.userId,session.tenant,[...new Set(session.roles)].sort()]);
}
export function sameIdentityOwner(a,b) {
  return !!a&&!!b&&actorText(a.actor)&&actorText(b.actor)&&a.actor===b.actor&&a.route===b.route&&a.credential===b.credential;
}
// Only explicit native catalog reads from PartsMasterPage may opt out of the shared read cache.
export function catalogIdentityReadOptions(path,opts) {
  if(opts?.catalogIdentityRead!==true)return null;
  const u=new URL(path,'https://catalog.fixture.invalid'),keys=[...u.searchParams.keys()];
  const list=u.pathname==='/api/parts'&&keys.every(k=>['q','category','warehouse','lowStockOnly'].includes(k))&&new Set(keys).size===keys.length;
  const metadata=['/api/v1/master/categories','/api/v1/master/warehouses','/api/v1/master/suppliers'].includes(u.pathname)&&!u.search;
  if(u.origin!=='https://catalog.fixture.invalid'||!path.startsWith('/')||u.hash||!(list||metadata)||
    (opts.method??'GET')!=='GET'||opts.body!==undefined||!actorText(opts.catalogCredential)||!(opts.signal instanceof AbortSignal))throw new Error('CATALOG_READ_SCOPE_INVALID');
  return {cache:'no-store',redirect:'error',_vcRefreshRetried:true,signal:opts.signal};
}
const listKeys=['count','totalCount','page','pageSize','totalPages','items'];
export function decodeNativePartList(raw) {
  if(!raw||typeof raw!=='object'||Array.isArray(raw)||Object.keys(raw).length!==listKeys.length||!listKeys.every(k=>Object.hasOwn(raw,k))||
    !Array.isArray(raw.items)||!Number.isSafeInteger(raw.totalCount)||raw.totalCount<0||raw.page!==1||raw.pageSize!==500||
    raw.count!==raw.items.length||raw.count!==Math.min(raw.totalCount,raw.pageSize)||raw.totalPages!==Math.max(1,Math.ceil(raw.totalCount/raw.pageSize))||
    !raw.items.every(rowIdentity))return null;
  return raw.items;
}
const keys=['projection','id','sku','oemCode','name','category','unit','warehouseCode','locationBin','compatibleModels','supersededBySku'];
const text=value=>value===null||(typeof value==='string'&&value.length<=16000);
export function decodeIdentity(raw,selected) {
  if(!raw||typeof raw!=='object'||Array.isArray(raw)||Object.keys(raw).length!==keys.length||!keys.every(k=>Object.hasOwn(raw,k))||
    raw.projection!==PROJECTION||!rowIdentity(raw)||!selected||raw.id!==selected.id||raw.sku!==selected.sku||
    !keys.slice(3).every(k=>text(raw[k]))) return null;
  return Object.fromEntries(keys.map(k=>[k,raw[k]]));
}
export async function readPartIdentity(selected,credential,signal,fetcher=fetch) {
  const path=identityPath(selected);
  if(!path||typeof credential!=='string'||!credential) return {kind:'held'};
  try {
    // Match the existing native API transport. Do not refresh/replay redirects or fall back to the full detail.
    const res=await fetcher(path,{method:'GET',credentials:'same-origin',headers:{'X-Api-Key':credential},
      cache:'no-store',redirect:'error',_vcRefreshRetried:true,signal});
    if (res.status===404) return {kind:'missing'};
    if (res.status===401||res.status===403||res.status===409) return {kind:'held'};
    if (res.status!==200||!/^application\/json(?:\s*;|$)/i.test(res.headers.get('content-type')||'')) return {kind:'error'};
    const data=decodeIdentity(await res.json(),selected);
    return data?{kind:'ready',data}:{kind:'held'};
  } catch {return {kind:'error'};}
}
export const recordedIdentityText=value=>typeof value==='string'&&value.trim()?value:'Chưa ghi';
