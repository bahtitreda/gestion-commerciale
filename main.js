const {app,BrowserWindow,ipcMain,dialog,shell,Menu}=require('electron');
const path=require('path'),fs=require('fs');
if(!app.requestSingleInstanceLock()){app.quit()}
const dir=()=>path.join(app.getPath('documents'),'Gestion Commerciale');
const file=()=>path.join(dir(),'donnees.json');
let win;
function ensure(){fs.mkdirSync(path.join(dir(),'sauvegardes'),{recursive:true})}
function backupDaily(){try{if(!fs.existsSync(file()))return;const d=new Date(),n=d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0');const b=path.join(dir(),'sauvegardes','donnees-'+n+'.json');if(!fs.existsSync(b))fs.copyFileSync(file(),b);const all=fs.readdirSync(path.join(dir(),'sauvegardes')).filter(f=>/^donnees-\d{4}-\d\d-\d\d\.json$/.test(f)).sort();while(all.length>60)fs.unlinkSync(path.join(dir(),'sauvegardes',all.shift()))}catch(e){}}
ipcMain.on('gc-load',e=>{try{ensure();e.returnValue=fs.existsSync(file())?fs.readFileSync(file(),'utf8'):null}catch(x){e.returnValue=null}});
ipcMain.on('gc-path',e=>{e.returnValue=dir()});
ipcMain.handle('gc-save',async(e,json)=>{ensure();const tmp=file()+'.tmp';await fs.promises.writeFile(tmp,json,'utf8');await fs.promises.rename(tmp,file());return true});
ipcMain.on('gc-save-sync',(e,json)=>{try{ensure();const tmp=file()+'.tmp';fs.writeFileSync(tmp,json,'utf8');fs.renameSync(tmp,file());e.returnValue=true}catch(x){e.returnValue=false}});
ipcMain.handle('gc-file',async(e,name,data)=>{const r=await dialog.showSaveDialog(win,{defaultPath:path.join(app.getPath('documents'),name)});if(r.canceled||!r.filePath)return'declined';await fs.promises.writeFile(r.filePath,typeof data==='string'?data:Buffer.from(data));shell.showItemInFolder(r.filePath);return'saved'});
ipcMain.handle('gc-open-dir',()=>{ensure();return shell.openPath(dir())});
function create(){
 win=new BrowserWindow({width:1360,height:880,minWidth:380,title:'Gestion Commerciale',icon:path.join(__dirname,'app','icon.png'),backgroundColor:'#ffe3dc',webPreferences:{preload:path.join(__dirname,'preload.js'),contextIsolation:true,nodeIntegration:false,sandbox:true}});
 win.loadFile(path.join(__dirname,'app','index.html'));
 win.webContents.setWindowOpenHandler(({url})=>{if(/^https?:/.test(url))shell.openExternal(url);return{action:'deny'}});
 win.webContents.on('will-navigate',(e,url)=>{if(!url.startsWith('file:')){e.preventDefault();if(/^https?:/.test(url))shell.openExternal(url)}});
 win.webContents.on('before-input-event',(e,i)=>{if(i.type==='keyDown'&&i.key==='F5')win.reload();if(i.type==='keyDown'&&i.key==='F12')win.webContents.toggleDevTools()});
}
app.on('second-instance',()=>{if(win){if(win.isMinimized())win.restore();win.focus()}});
app.whenReady().then(()=>{Menu.setApplicationMenu(null);ensure();backupDaily();create()});
app.on('window-all-closed',()=>app.quit());
