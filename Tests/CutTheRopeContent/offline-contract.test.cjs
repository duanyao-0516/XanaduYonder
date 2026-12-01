const {test}=require('node:test');
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const root=path.resolve(__dirname,'../..');
const file=path.join(root,'ThirdParty/CutTheRopeContent/offline-interface.js');
function harness(native){
 const data=new Map(),listeners={};
 const w={CutTheRopeNative:native,location:{search:''},document:{hidden:false,addEventListener(n,f){listeners[n]=f;}},addEventListener(n,f){listeners[n]=f;},dispatchEvent(){},localStorage:{getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,v),removeItem:k=>data.delete(k)},console,CustomEvent:class{constructor(name,init){this.type=name;this.detail=init?.detail;}}};
 w.window=w;const c=vm.createContext(w);vm.runInContext(fs.readFileSync(file,'utf8'),c);return {w,data,listeners};
}
test('offline interface implementation exists',()=>assert.ok(fs.existsSync(file),'missing offline interface'));
test('offline host enables the original fixed-English options layout',()=>{const {w}=harness();assert.equal(w.GameInterface.hasFeature('force_english'),true);assert.equal(w.GameInterface.getCurrentLanguage(),'en')});
test('saves round-trip original serialized values with synchronous durable writes',()=>{const calls=[];const {w}=harness({writeSave(k,v){calls.push([k,v]);return true},readSave(){return '{"v":3}'},removeSave(){return true}});w.GameInterface.storage.setItem('CTR','{"v":3}');assert.deepEqual(calls,[['CTR','{"v":3}']]);assert.equal(w.GameInterface.storage.getItem('CTR'),'{"v":3}');assert.equal(w.CutTheRopeOffline.flush(),true)});
test('failed native writes throw and remain visible through flush',()=>{const errors=[];const {w}=harness({writeSave(){return false},readSave(){return null},reportError:e=>errors.push(e)});assert.throws(()=>w.GameInterface.storage.setItem('CTR','{}'),/save/i);assert.equal(w.CutTheRopeOffline.flush(),false);assert.equal(errors.length,1)});
test('host pause and mute are explicit idempotent transitions',()=>{const {w}=harness();const p=[],m=[];w.GameInterface.onPauseStateChange(v=>p.push(v));w.GameInterface.onMuteStateChange(v=>m.push(v));w.CutTheRopeOffline.setHostPaused(true);w.CutTheRopeOffline.setHostPaused(true);w.CutTheRopeOffline.setHostPaused(false);w.CutTheRopeOffline.setSoundEnabled(false);assert.deepEqual(p,[true,false]);assert.deepEqual(m,[true,false,true]);assert.equal(w.GameInterface.isPaused(),false)});
test('unsupported features are disabled and continuations resolve without rewards',async()=>{const {w}=harness();for(const f of ['intro','rewarded','iap','xmas','privacy'])assert.equal(w.GameInterface.hasFeature(f),false);await w.GameInterface.gameStart(1);assert.equal((await w.GameInterface.showRewardedAd()).isRewardGranted,false);assert.equal(w.GameInterface.isRewardedAdAvailable(),false)});
test('an unrelated successful save cannot hide a failed progress write',()=>{let fail=true;const {w}=harness({writeSave(k){return k!=='CTR'||!fail},readSave(){return null},reportError(){}});assert.throws(()=>w.GameInterface.storage.setItem('CTR','{}'));w.GameInterface.storage.setItem('tut','true');assert.equal(w.CutTheRopeOffline.flush(),false);fail=false;w.GameInterface.storage.setItem('CTR','{}');assert.equal(w.CutTheRopeOffline.flush(),true)});
test('flush synchronously serializes pending in-game progress before returning',()=>{const {w,data}=harness();w.CutTheRopeOffline.attachGame(()=>w.GameInterface.storage.setItem('CTR','{"v":3}'));assert.equal(w.CutTheRopeOffline.flush(),true);assert.equal(data.get('cut-the-rope:CTR'),'{"v":3}')});
test('removing a native-paused web view does not serialize the same exit again',()=>{
 for(const native of [undefined,{}]){
  const {w,listeners}=harness(native);
  let saves=0;
  w.CutTheRopeOffline.attachGame(()=>saves++);
  w.CutTheRopeOffline.setHostPaused(true);
  w.CutTheRopeOffline.flush();
  w.document.hidden=true;
  listeners.visibilitychange();listeners.pagehide();
  assert.equal(saves,native?1:3);
 }
 const {w,listeners}=harness({});
 let unexpectedHide=0;
 w.CutTheRopeOffline.attachGame(()=>unexpectedHide++);
 w.document.hidden=true;listeners.visibilitychange();
 assert.equal(unexpectedHide,1);
});
test('a pause received during loading is delivered when game listeners attach',()=>{const {w}=harness(),states=[];w.CutTheRopeOffline.setHostPaused(true);w.GameInterface.onPauseStateChange(value=>states.push(value));assert.deepEqual(states,[true])});
test('recovery replays each exact failed operation only on explicit retry',()=>{
 let fail=true; const disk=new Map([['flag','old']]), warnings=[], fatal=[];
 const {w,listeners}=harness({writeSave(k,v){if(fail)return false;disk.set(k,v);return true;},
   removeSave(k){if(fail)return false;disk.delete(k);return true;},
   reportSaveFailure:e=>warnings.push(e),reportError:e=>fatal.push(e),ready(){}});
 const {storage}=w.GameInterface;w.GameInterface.gameReady();
 let thrown;try{storage.setItem('CTR','new progress')}catch(error){thrown=error}
 listeners.error({error:thrown});listeners.unhandledrejection({reason:thrown});
 assert.throws(()=>storage.removeItem('flag'));assert.equal(warnings.length,2);assert.deepEqual(fatal,[]);
 fail=false;assert.equal(w.CutTheRopeOffline.flush(),false);assert.deepEqual([...disk],[['flag','old']]);
 assert.equal(w.CutTheRopeOffline.retrySave(),true);assert.deepEqual([...disk],[['CTR','new progress']]);
});
