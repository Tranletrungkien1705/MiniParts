import test from 'node:test';
import assert from 'node:assert/strict';
import {EMPTY_LINKS,traceSkuInput,tracePath,fitmentReadOptions,readFitmentCatalog,modelReference,recordedQty,recordedDirection,recordedText,interpretTrace} from './parts-fitment-reference-model.mjs';
const org='11111111-1111-4111-8111-111111111111',foreign='22222222-2222-4222-8222-222222222222';
const model=(id=1,orgId=org)=>({id,orgId,brand:'ZZTEST',vinPrefix:'NOT-RENDERED'});
const fit=(id=2,orgId=org)=>({id,orgId,partSku:'A',vehicleModelId:1,modelLabel:'ZZTEST model',positionNote:'ZZTEST note',qtyPerVehicle:1});
const rule=(oldSku,newSku,id=3,orgId=org)=>({id,orgId,oldSku,newSku,direction:'OneWay',reason:'ZZTEST'});
const catalog=()=>({vehicleModels:[model()],fitments:[fit()],supersessions:[rule('A','B')]});
const response=(chain)=>({inputSku:chain[0],isSuperseded:chain.length>1,latestSku:chain.at(-1),latestName:'BACKEND DEFAULT',latestPrice:0,latestAvailableQty:0,chain,predecessors:[]});
test('blank and exact explicit code, no sample or traversal',()=>{
 assert.equal(traceSkuInput(' A '),'A');assert.equal(tracePath(' a+1 '),'/api/v1/supersession/trace/a%2B1');
 for(const x of [null,'','  ','..','.','A/B','A\\B','A?x','A#x','A%2fB','A\nB','A'.repeat(201),'\ud800'])assert.equal(tracePath(x),null);
});
test('read options only exact opt-in GET list/trace; no broad native API behavior change',()=>{
 const signal=new AbortController().signal;
 assert.deepEqual(fitmentReadOptions('/api/v1/master/fitment-supersession',{fitmentReadOnce:true,signal}),{cache:'no-store',redirect:'error',_vcRefreshRetried:true,signal});
 assert.deepEqual(fitmentReadOptions(tracePath('A'),{fitmentReadOnce:true}),{cache:'no-store',redirect:'error',_vcRefreshRetried:true});
 for(const [path,opts] of [['/api/v1/master/fitment-supersession',{}],['/api/v1/master/fitment-supersession',{fitmentReadOnce:true,method:'POST'}],['/api/v1/master/fitment-supersession',{fitmentReadOnce:true,body:{}}],['/api/v1/master/categories',{fitmentReadOnce:true}],['/api/v1/supersession/trace/A?other=1',{fitmentReadOnce:true}],['/api/v1/supersession/trace/A%2FB',{fitmentReadOnce:true}]])assert.deepEqual(fitmentReadOptions(path,opts),{});
});
test('exact native list shape incl known empty, no fabricated defaults',()=>{
 assert.deepEqual(readFitmentCatalog(EMPTY_LINKS()),EMPTY_LINKS());assert.deepEqual(readFitmentCatalog(catalog()),catalog());
 assert.equal(readFitmentCatalog({fitments:[],supersessions:[]}),null);
});
test('mixed Org, missing Org, duplicate IDs rejected; no inferred tenant authority',()=>{
 const x=catalog();assert.equal(readFitmentCatalog({...x,fitments:[fit(2,foreign)]}),null);
 assert.equal(readFitmentCatalog({...x,fitments:[{...fit(),orgId:null}]}),null);
 assert.equal(readFitmentCatalog({...x,fitments:[fit(),fit()]}),null);
 assert.equal(readFitmentCatalog({...x,supersessions:[{...rule('A','B'),newSku:null}]}),null);
});
test('recorded model relation uses exact ID and same returned Org; orphan not confirmed',()=>{
 assert.equal(modelReference(fit(),[model()]),1);assert.equal(modelReference(fit(),[model(1,foreign)]),null);
 assert.equal(modelReference(fit(),[model(2)]),null);assert.equal(modelReference(fit(),[model(),model()]),null);
});
test('neutral display of stored direction and quantities, explicit zero vs unknown',()=>{
 assert.equal(recordedDirection('OneWay'),'Một chiều (đã ghi)');assert.equal(recordedDirection('TwoWay'),'Hai chiều (đã ghi)');
 assert.equal(recordedDirection('Interchangeable'),'Hướng lưu: Interchangeable');
 assert.equal(recordedQty(0),'0');for(const x of [null,undefined,-1,'0',NaN,Infinity,1.5])assert.equal(recordedQty(x),'Chưa rõ');
 assert.equal(recordedText(''),'Chưa rõ');
});
test('exact source-bound path only; native stock/price/name omitted',()=>{
 const val=interpretTrace('a',response(['A','B']),[rule('A','B')]);
 assert.deepEqual(val,{kind:'RECORDED_PATH',input:'a',path:['A','B']});
 assert.equal(Object.hasOwn(val,'latestPrice'),false);assert.equal(Object.hasOwn(val,'latestAvailableQty'),false);
});
test('missing input path response cannot prove SKU exists or zero stock/price',()=>{
 assert.deepEqual(interpretTrace('X',response(['X']),[]),{kind:'NO_PATH',input:'X',path:[]});
});
test('ambiguous source link across targets holds arbitrary first branch',()=>{
 assert.deepEqual(interpretTrace('A',response(['A','B']),[rule('A','B'),rule('A','C',4)]),{kind:'BRANCH',input:'A',path:[],branchCode:'A',candidateCount:2});
 assert.equal(interpretTrace('A',response(['A','B','C']),[rule('A','B'),rule('B','C',4),rule('B','D',5)]).kind,'BRANCH');
});
test('server fallback not in recorded rules or source inconsistency is unconfirmed',()=>{
 assert.deepEqual(interpretTrace('A',response(['A','B']),[]),{kind:'UNCONFIRMED_LINK',input:'A',path:['A','B']});
 assert.equal(interpretTrace('A',response(['A','B']),[rule('A','C')]).kind,'UNCONFIRMED_LINK');
 assert.equal(interpretTrace('A',response(['A','B']),[rule('A','B'),rule('B','C',4)]).kind,'UNCONFIRMED_LINK');
});
test('cycle at terminal held and duplicate response rejected',()=>{
 assert.equal(interpretTrace('A',response(['A','B']),[rule('A','B'),rule('B','A',4)]).kind,'CYCLE');
 assert.equal(interpretTrace('A',response(['A','B','A']),[rule('A','B'),rule('B','A',4)]).kind,'MALFORMED');
});
test('ten hops always flagged truncated; never claim terminal latest',()=>{
 const chain=Array.from({length:11},(_,i)=>'P'+i),rules=chain.slice(0,-1).map((x,i)=>rule(x,chain[i+1],i+1));
 assert.equal(interpretTrace('P0',response(chain),rules).kind,'TRUNCATED');
 assert.equal(interpretTrace('P0',response([...chain,'P11']),rules).kind,'MALFORMED');
});
test('wrong owner/code, malformed flags, mismatched terminal and null array held',()=>{
 const r=response(['A','B']),rules=[rule('A','B')];
 for(const val of [{...r,inputSku:'X'},{...r,latestSku:'X'},{...r,isSuperseded:false},{...r,chain:null},{...r,chain:['A','']},null])assert.equal(interpretTrace('A',val,rules).kind,'MALFORMED');
 assert.equal(interpretTrace('B',r,rules).kind,'MALFORMED');
});

test('non-ASCII SKU exactness avoids JS uppercase expansion collision',()=>{
 assert.equal(interpretTrace('ß',response(['SS','B']),[rule('SS','B')]).kind,'MALFORMED');
});
