const fs = require('fs');
const names = fs.readFileSync('domains.txt','utf8').split(/\r?\n/).map(x=>x.trim().toLowerCase()).filter(x=>x && !x.startsWith('#'));
names.push('probe.focusguard.invalid');
const bits=new Uint8Array(786432);
function hash(s,seed) {
  let n=seed;
  for(let i=0;i<s.length;i++) n=(n*31+s.charCodeAt(i))>>>0;
  return n;
}
function pair(s) {
  let a=2166136261,b=5381;
  for(let i=0;i<s.length;i++){
    let c=s.charCodeAt(i);
    a=((a^c)*65599)>>>0;
    b=(b*33+c)>>>0;
  }
  return [a,b|1];
}
for(const name of names){
  let [a,b]=pair(name);
  for(let i=0;i<9;i++){
    const n=(a>>>0)%4718592;
    bits[Math.floor(n/6)]|=1<<(n%6);
    a=(a+b)>>>0;
  }
}
const alphabet='ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';
const table=Array.from(bits,x=>alphabet[x]).join('');
const pac='var table="'+table+'";\n'+
'function maybe(s){var a=2166136261,b=5381,i,c,n;for(i=0;i<s.length;i++){c=s.charCodeAt(i);a=((a^c)*65599)>>>0;b=(b*33+c)>>>0;}b=b|1;for(i=0;i<9;i++){n=(a>>>0)%4718592;if(!(("'+alphabet+'".indexOf(table.charAt(Math.floor(n/6))))&(1<<(n%6))))return false;a=(a+b)>>>0;}return true;}\n'+
'function FindProxyForURL(url,host){host=host.toLowerCase().replace(/\\.+$/,"");if(isPlainHostName(host)||host.indexOf(":")>=0||/^(127\\.|10\\.|172\\.(1[6-9]|2[0-9]|3[01])\\.|192\\.168\\.)/.test(host))return "DIRECT";while(host.indexOf(".")>0){if(maybe(host))return "PROXY 127.0.0.1:39174";host=host.substring(host.indexOf(".")+1);}return "ROUTE";}';
const fn=new Function('isPlainHostName',pac+';return FindProxyForURL;')(x=>!x.includes('.'));
for(const host of names) if(!fn('',host).includes('39174'))throw Error(host);
for(const host of ['www.google.com','chatgpt.com','youtube.com','steampowered.com'])console.log(host,fn('',host));
fs.writeFileSync('filter.pac.in',pac);
const list=names.sort();
fs.writeFileSync('index.txt',list.join('\n')+'\n');
console.log(list.length,table.length);
