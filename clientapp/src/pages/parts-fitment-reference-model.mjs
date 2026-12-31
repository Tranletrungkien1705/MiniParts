// Read-only interpretation of the native Wave2 list + trace responses. No stock, price, fit or repair inference.
export const EMPTY_LINKS=()=>({vehicleModels:[],fitments:[],supersessions:[]});
// Native SKU codes are compared ASCII-case-insensitively; non-ASCII stays exact rather than folding different IDs.
const fold=value=>value.replace(/[a-z]/g,char=>char.toUpperCase());
const id=value=>Number.isSafeInteger(value)&&value>0;
const text=value=>typeof value==='string';
const nullableText=value=>value===null||value===undefined||text(value);
const org=value=>text(value)&&/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(value)&&!/^0{8}(?:-0{4}){3}-0{12}$/.test(value);
const cleanCode=value=>text(value)&&value===value.trim()&&value.length>0&&value.length<=200&&!/[\u0000-\u001f\u007f-\u009f]/u.test(value);
export function traceSkuInput(value){
  if(!text(value))return null;
  const sku=value.trim();
  // Reject path separators, traversal and encoded-path percent escapes; do not synthesize a SKU.
  if(!cleanCode(sku)||sku==='.'||sku==='..'||/[\/\\?#%]/.test(sku))return null;
  try{encodeURIComponent(sku)}catch{return null}
  return sku;
}
export function tracePath(value){
  const sku=traceSkuInput(value);
  return sku===null?null:'/api/v1/supersession/trace/'+encodeURIComponent(sku);
}
export function fitmentReadOptions(path,options={}){
  const explicit=options.fitmentReadOnce===true&&(options.method===undefined||options.method==='GET')&&options.body===undefined;
  if(!explicit)return {};
  const prefix='/api/v1/supersession/trace/';
  let traceExact=false;
  if(typeof path==='string'&&path.startsWith(prefix)){
    try{const sku=decodeURIComponent(path.slice(prefix.length));traceExact=tracePath(sku)===path}catch{}
  }
  if(path!=='/api/v1/master/fitment-supersession'&&!traceExact)return {};
  return {cache:'no-store',redirect:'error',_vcRefreshRetried:true,...(options.signal?{signal:options.signal}:{})};
}
export function readFitmentCatalog(result){
  if(!result||typeof result!=='object'||!Array.isArray(result.vehicleModels)||!Array.isArray(result.fitments)||!Array.isArray(result.supersessions))return null;
  const groups=[result.vehicleModels,result.fitments,result.supersessions],owners=new Set();
  for(const rows of groups){
    const ids=new Set();
    for(const row of rows){
      if(!row||typeof row!=='object'||!id(row.id)||ids.has(row.id)||!org(row.orgId))return null;
      ids.add(row.id);owners.add(row.orgId.toLowerCase());
    }
  }
  if(owners.size>1)return null;
  if(result.fitments.some(row=>!cleanCode(row.partSku)||!id(row.vehicleModelId)||!nullableText(row.modelLabel)||!nullableText(row.positionNote)))return null;
  if(result.supersessions.some(row=>!cleanCode(row.oldSku)||!cleanCode(row.newSku)||!nullableText(row.direction)||!nullableText(row.reason)))return null;
  return {vehicleModels:result.vehicleModels,fitments:result.fitments,supersessions:result.supersessions};
}
export function recordedDirection(value){
  if(value==='OneWay')return 'Một chiều (đã ghi)';
  if(value==='TwoWay')return 'Hai chiều (đã ghi)';
  return cleanCode(value)?'Hướng lưu: '+value:'Chưa rõ';
}
export const recordedQty=value=>Number.isSafeInteger(value)&&value>=0?String(value):'Chưa rõ';
export const recordedText=value=>text(value)&&value.trim()?value:'Chưa rõ';
export function modelReference(row,models){
  if(!row||!Array.isArray(models)||!id(row.vehicleModelId)||!org(row.orgId))return null;
  const matches=models.filter(m=>m?.id===row.vehicleModelId&&org(m.orgId)&&m.orgId.toLowerCase()===row.orgId.toLowerCase());
  return matches.length===1?matches[0].id:null;
}
export function interpretTrace(requested,result,rules){
  const input=traceSkuInput(requested);
  const held=kind=>({kind,input,path:[]});
  if(!input||!result||typeof result!=='object'||!Array.isArray(rules)||!cleanCode(result.inputSku)||fold(result.inputSku)!==fold(input)||
      !Array.isArray(result.chain)||result.chain.length<1||result.chain.length>11||!result.chain.every(cleanCode)||
      !cleanCode(result.latestSku)||fold(result.chain[0])!==fold(input)||fold(result.chain.at(-1))!==fold(result.latestSku)||
      result.isSuperseded!==(result.chain.length>1))return held('MALFORMED');
  const chain=result.chain.map(fold);
  if(new Set(chain).size!==chain.length)return held('MALFORMED');
  if(rules.some(r=>!r||!cleanCode(r.oldSku)||!cleanCode(r.newSku)))return held('MALFORMED');
  const targets=code=>[...new Set(rules.filter(r=>fold(r.oldSku)===code).map(r=>fold(r.newSku)))];
  for(let i=0;i<chain.length;i++){
    const candidates=targets(chain[i]);
    if(candidates.length>1)return {...held('BRANCH'),branchCode:result.chain[i],candidateCount:candidates.length};
    if(i+1<chain.length&&candidates[0]!==chain[i+1])return {kind:'UNCONFIRMED_LINK',input,path:result.chain.slice()};
    if(i===chain.length-1&&candidates.length===1&&chain.includes(candidates[0]))return held('CYCLE');
    if(i===chain.length-1&&candidates.length===1&&chain.length<11)return {kind:'UNCONFIRMED_LINK',input,path:result.chain.slice()};
  }
  if(chain.length===1)return held('NO_PATH');
  if(chain.length===11)return {kind:'TRUNCATED',input,path:result.chain.slice()};
  return {kind:'RECORDED_PATH',input,path:result.chain.slice()};
}
