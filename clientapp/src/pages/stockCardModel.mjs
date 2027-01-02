// Exact native MiniParts stock-card read contract. This is a UI receipt, not a permission grant.
export const STOCK_CARD_CREDENTIAL_EVENT = 'miniparts:warehouse-credential-changed';
export const STOCK_CARD_ROUTE = '/operations/movements';
export const STOCK_CARD_LIMIT = 500;
const filterTypes = new Set(['IN','OUT','PO_IN','WORKSHOP_OUT','WORKSHOP_RETURN','TRANSFER_OUT','TRANSFER_IN','CYCLE_ADJUST','ORDER_OUT','ORDER_CANCEL','RMA_IN']);
const nonBlank = value => typeof value === 'string' && value.trim().length > 0;
const integer = value => Number.isSafeInteger(value);
const nullText = value => value === null || typeof value === 'string';
const exactKeys = (value,keys) => !!value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).length === keys.length && keys.every(key => Object.hasOwn(value,key));
export const stockCardFilterKey = ({sku,type,warehouse}) => JSON.stringify([sku,type,warehouse]);
export function stockCardPath(filters) {
  const {sku,type,warehouse}=filters||{};
  if(typeof sku !== 'string' || typeof type !== 'string' || typeof warehouse !== 'string' || (type && !filterTypes.has(type))) return null;
  const qs = new URLSearchParams({take:String(STOCK_CARD_LIMIT)});
  if(sku.trim()) qs.set('sku',sku.trim());
  if(type) qs.set('movementType',type);
  if(warehouse) qs.set('warehouse',warehouse);
  return '/api/stock-card?' + qs.toString();
}
export function stockCardReadOptions(path,opts) {
  if(opts?.stockCardRead !== true) return null;
  const origin = 'https://stock-card.fixture.invalid', u = new URL(path,origin), keys = [...u.searchParams.keys()];
  if(typeof path !== 'string' || !path.startsWith('/api/stock-card?') || u.origin !== origin || u.pathname !== '/api/stock-card' || u.hash ||
     u.searchParams.get('take') !== String(STOCK_CARD_LIMIT) || !keys.every(key => ['take','sku','movementType','warehouse'].includes(key)) ||
     new Set(keys).size !== keys.length || stockCardPath({sku:u.searchParams.get('sku')||'',type:u.searchParams.get('movementType')||'',warehouse:u.searchParams.get('warehouse')||''})!==path || (u.searchParams.has('movementType') && !filterTypes.has(u.searchParams.get('movementType'))) ||
     (opts.method ?? 'GET') !== 'GET' || opts.body !== undefined || opts.catalogIdentityRead===true || opts.fitmentReadOnce===true || !nonBlank(opts.stockCardCredential) || !(opts.signal instanceof AbortSignal)) {
    throw new Error('STOCK_CARD_READ_SCOPE_INVALID');
  }
  return {cache:'no-store',redirect:'error',_vcRefreshRetried:true,signal:opts.signal};
}
const envelopeKeys = ['count','totalCount','page','pageSize','totalPages','items'];
const rowKeys = ['id','sku','partName','movementType','qty','balanceAfter','unitCost','refNo','warehouseCode','binCode','note','createdBy','at'];
function rowValid(r,filters) {
  if(!exactKeys(r,rowKeys) || !integer(r.id) || r.id <= 0 || !nonBlank(r.sku) || !nonBlank(r.partName) ||
     !nonBlank(r.movementType) || !integer(r.qty) || !integer(r.balanceAfter) || typeof r.unitCost !== 'number' ||
     !Number.isFinite(r.unitCost) || !nonBlank(r.warehouseCode) || !nonBlank(r.at) || !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})?$/.test(r.at) || !Number.isFinite(Date.parse(r.at)) ||
     ![r.refNo,r.binCode,r.note,r.createdBy].every(nullText)) return false;
  const s=filters.sku.trim().toUpperCase(), type=filters.type.trim(), wh=filters.warehouse.trim();
  // The native service uses Contains(uppercase input) for SKU and exact trimmed type/warehouse.
  // A collation-ambiguous/mismatched returned row is held; never infer or relabel its identity.
  return (!s || r.sku.includes(s)) && (!type || r.movementType === type) && (!wh || r.warehouseCode === wh);
}
export function decodeStockCard(raw,filters) {
  if(!stockCardPath(filters) || !exactKeys(raw,envelopeKeys) || !Array.isArray(raw.items) ||
     !integer(raw.count) || !integer(raw.totalCount) || raw.totalCount < 0 || raw.count !== raw.items.length ||
     raw.page !== 1 || raw.pageSize !== STOCK_CARD_LIMIT || raw.count !== Math.min(raw.totalCount,STOCK_CARD_LIMIT) ||
     raw.totalPages !== Math.max(1,Math.ceil(raw.totalCount/STOCK_CARD_LIMIT)) || !raw.items.every(r=>rowValid(r,filters)) ||
     !raw.items.every((r,index)=>index===0 || raw.items[index-1].id>r.id)) return null;
  return {items:raw.items,totalCount:raw.totalCount,count:raw.count,limited:raw.totalCount>raw.count};
}
export function sameStockCardOwner(a,b) {
  return !!a && !!b && nonBlank(a.actor) && a.actor===b.actor && a.route===b.route && a.credential===b.credential;
}
export function stockCardOwner(actor,blocked=false) {
  try {
    if(blocked || !nonBlank(actor) || document.hidden || window.location.pathname!==STOCK_CARD_ROUTE) return null;
    return {actor,route:window.location.pathname+window.location.search+window.location.hash,credential:localStorage.getItem('miniparts_apikey')||'demo-parts'};
  } catch {return null;}
}
