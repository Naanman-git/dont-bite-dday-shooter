const fs = require('fs');
const path = require('path');
const dir = path.resolve(__dirname,'..');
const web = path.join(dir,'Web');
const assets = path.join(dir,'Runner/Assets/Resources/Front');
const read = name => fs.readFileSync(path.join(assets,name),'base64');
const textures = {};
for(const name of ['wood','earth','post'])textures[name]='data:image/jpeg;base64,'+read(name+'.jpg');
textures.weave='data:image/png;base64,'+read('weave.png');
const models = {};
for(const name of ['Trench','Infantry','Arms','Rifle'])models[name]=read(name+'.bytes');
const bundle='const textures='+JSON.stringify(textures)+';\nconst models='+JSON.stringify(models)+';\n';
fs.writeFileSync(path.join(web,'front.js'),bundle);
const standalone=fs.readFileSync(path.join(web,'index.html'),'utf8').replace(/<script src="([^"]+)"><\/script>/g,
 (_,file)=>'<script>'+fs.readFileSync(path.join(web,file),'utf8')+'</script>');
fs.writeFileSync(path.join(dir,'Dont-Bite.html'),standalone);
