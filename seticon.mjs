import * as ResEdit from 'resedit';import * as PE from 'pe-library';import fs from 'fs';
const p='dist/win-unpacked/Gestion Commerciale.exe';
const exe=PE.NtExecutable.from(fs.readFileSync(p),{ignoreCert:true});const res=PE.NtExecutableResource.from(exe);
const ico=ResEdit.Data.IconFile.from(fs.readFileSync('build/icon.ico'));
const ids=ResEdit.Resource.IconGroupEntry.fromEntries(res.entries).map(e=>e.id);
ResEdit.Resource.IconGroupEntry.replaceIconsForResource(res.entries,ids[0]??1,1033,ico.icons.map(i=>i.data));
const vi=ResEdit.Resource.VersionInfo.fromEntries(res.entries)[0];
if(vi){vi.setStringValues({lang:1033,codepage:1200},{ProductName:'Gestion Commerciale',FileDescription:'Gestion Commerciale',CompanyName:'Gestion Commerciale',OriginalFilename:'Gestion Commerciale.exe',InternalName:'Gestion Commerciale'});vi.setFileVersion(1,0,0,0,1033);vi.setProductVersion(1,0,0,0,1033);vi.outputToResourceEntries(res.entries)}
res.outputResource(exe);fs.writeFileSync(p,Buffer.from(exe.generate()));console.log('icon ok',ids);
