using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Panel.Core;
namespace Panel.Desktop;
public partial class MainWindow {
 readonly ObservableCollection<ProgramSlot> slotStates=new(Enumerable.Range(0,90).Select(i=>new ProgramSlot((byte)i,SlotState.Unknown)));
 readonly DateTime?[] slotReadAt=new DateTime?[90];
 bool changingSlots;
 void ForgetSlots() {
  changingSlots=true;int selected=Slot.SelectedIndex;
  for(int i=0;i<90;i++){slotStates[i]=new((byte)i,SlotState.Unknown);slotReadAt[i]=null;}
  Slot.SelectedIndex=selected;changingSlots=false;ShowSlotDetail();
 }
 void ShowSlotDetail() {
  if(SlotDetail==null||Slot.SelectedIndex<0)return;
  var slot=slotStates[Slot.SelectedIndex];
  string detail=slot.State switch {
   SlotState.Empty=>"Empty — ready for a saved upload.",
   SlotState.Occupied=>"Occupied — use Play slot to see it on the panel. The image/GIF cannot be read back into this editor.",
   _=>"Contents unknown — connect and refresh. Unknown does not mean empty."
  };
  SlotDetail.Text=$"Program {slot.Id+1}: {detail}"+(slotReadAt[slot.Id] is DateTime at?$"\nLast checked {at:T}.":"")+"\nTemporary preview does not save to this slot.";
 }
 async void SlotChanged(object sender,SelectionChangedEventArgs e) {
  if(changingSlots||!ready)return;ShowSlotDetail();
  if(client.IsConnected&&operation==null)await Run("Reading selected slot",ct=>ReadSlotsSafely(ct,[SelectedSlot]));
 }
 async Task ReadSlotsSafely(CancellationToken ct,byte[]? ids=null) {
  ids??=Enumerable.Range(0,90).Select(i=>(byte)i).ToArray();int selected=Slot.SelectedIndex;
  changingSlots=true;foreach(byte id in ids){slotStates[id]=new(id,SlotState.Unknown);slotReadAt[id]=null;}
  Slot.SelectedIndex=selected;changingSlots=false;ShowSlotDetail();
  try {
   var result=await client.ReadSlotsAsync(ids,ct);changingSlots=true;
   foreach(var item in result){slotStates[item.Id]=item;slotReadAt[item.Id]=DateTime.Now;}
   Slot.SelectedIndex=selected;changingSlots=false;ShowSlotDetail();
   AppendLog($"Slot query: {result.Count(s=>s.State==SlotState.Occupied)} occupied, {result.Count(s=>s.State==SlotState.Empty)} empty, {result.Count(s=>s.State==SlotState.Unknown)} unknown.");
  } catch(OperationCanceledException){throw;}
  catch(Exception ex){AppendLog("Slot status unavailable: "+ex.Message);ShowSlotDetail();}
  finally {changingSlots=false;}
 }
 async void RefreshSlots(object sender,RoutedEventArgs e)=>await Run("Refreshing stored programs",ct=>ReadSlotsSafely(ct));
 async void DeleteSlot(object sender,RoutedEventArgs e)=>await ConfirmDelete([SelectedSlot]);
 async void DeleteAllSlots(object sender,RoutedEventArgs e)=>await ConfirmDelete(Enumerable.Range(0,90).Select(i=>(byte)i).ToArray());
 async Task ConfirmDelete(byte[] ids) {
  if(operation!=null)return;
  if(!client.IsConnected){Status.Text="Connect to a panel before deleting programs.";return;}
  string target=ids.Length==1?$"program {ids[0]+1}":"ALL 90 numbered program slots (1–90), including preloaded artwork in those slots";
  if(MessageBox.Show(this,$"Permanently delete {target} from {client.Name}?\n\nThe app cannot back up artwork from the panel. This cannot be undone. Files on your PC are kept. This does not format the device or erase firmware/settings.\n\nContinue?","Delete stored programs",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  await Run("Deleting stored programs",async ct=> {
   try {await client.SendAsync(ProgramSlots.Delete(ids),2,ct);}finally {ForgetSlots();}
   await ReadSlotsSafely(ct,ids);
   if(ids.Any(id=>slotStates[id].State!=SlotState.Empty))throw new InvalidOperationException("Deletion could not be fully verified. Some slots are occupied or unknown; refresh before uploading.");
   AppendLog($"Verified empty: {ids.Length} program slot(s). Reserved slots and device settings were not targeted.");
  });
 }
}
