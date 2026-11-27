namespace Panel.Core;
public enum SlotState { Unknown, Empty, Occupied }
public sealed record ProgramSlot(byte Id,SlotState State,string Key="") {
 public override string ToString()=>$"Program {Id+1} · {(State==SlotState.Occupied?"● Occupied":State==SlotState.Empty?"○ Empty":"? Unknown")}";
}
public static class ProgramSlots {
 public static byte[] ValidateIds(IEnumerable<byte> ids) {
  var a=ids.ToArray();if(a.Length<1||a.Length>90||a.Any(i=>i>=90)||a.Distinct().Count()!=a.Length)throw new ArgumentException("Select distinct slots from 1 to 90.");return a;
 }
 public static byte[] Delete(IEnumerable<byte> ids)=>Protocol.Tlv(8,[0,..ValidateIds(ids)]);
 public static IReadOnlyList<ProgramSlot> Parse(byte[] value,IEnumerable<byte> requested) {
  var ids=ValidateIds(requested);var found=new Dictionary<byte,ProgramSlot>();
  if(value.Length%21!=0)throw new InvalidDataException("Invalid stored-program response length.");
  for(int p=0;p<value.Length;p+=21) {
   byte id=value[p];if(!ids.Contains(id)||found.ContainsKey(id))throw new InvalidDataException("Unexpected or duplicate program slot.");
   byte[] key=value.AsSpan(p+1,20).ToArray();
   var state=key.All(b=>b==0)?SlotState.Empty:key.All(b=>b==255)?SlotState.Unknown:SlotState.Occupied;
   found.Add(id,new(id,state,Convert.ToHexString(key)));
  }
  return ids.Select(id=>found.GetValueOrDefault(id)??new ProgramSlot(id,SlotState.Unknown)).ToArray();
 }
}
