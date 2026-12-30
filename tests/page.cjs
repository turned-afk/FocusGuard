const assert=require("node:assert/strict"),fs=require("fs"),vm=require("vm");
const html=fs.readFileSync("blocked-demo.html","utf8");
const script=html.split("<script>")[1].split("</script>")[0];
for(const state of [null,{indefinite:true},{mode:0,end:145000},{mode:2,end:145000},{mode:3,end:145000}]){
  const tree={};let now=100000,next;
  class Clock extends Date{static now(){return now}}
  const doc={querySelector:q=>tree[q]??(tree[q]={hidden:q==="section"})};
  vm.runInNewContext(script.replace(/const STATE=.*?;/,"const STATE="+JSON.stringify(state)+";"),{document:doc,Date:Clock,setTimeout:f=>next=f});
  if(state?.end){
    assert.equal(tree.time.textContent,"00:00:45");assert.equal(tree.section.hidden,false);
    now=145001;next();assert.equal(tree.section.hidden,true);
    assert.equal(tree.h1.textContent,"Время истекло");
  }else assert(!next);
}
console.log("PASS: offline HTML, indefinite, countdown, expiry");
