const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('gcNative',{
 load:()=>ipcRenderer.sendSync('gc-load'),
 dir:()=>ipcRenderer.sendSync('gc-path'),
 save:json=>ipcRenderer.invoke('gc-save',json),
 saveSync:json=>ipcRenderer.sendSync('gc-save-sync',json),
 saveFile:(name,data)=>ipcRenderer.invoke('gc-file',name,data),
 openDir:()=>ipcRenderer.invoke('gc-open-dir')
});
