using CakePet.Core;
if(args is ["--mouse",var rigPath]){MouseTests.Run(rigPath);return;}
static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"cakepet-"+Guid.NewGuid());
Directory.CreateDirectory(root);
try
{
 Assert(CatProfiles.Display("萤绒绒")=="萤绒绒"&&CatProfiles.Short("萤绒绒")=="咪"&&
        CatProfiles.Prop("萤绒绒")=="橡木卷"&&CatTemplates.IsFoodArt("萤绒绒"),"firefly names and food");
 Assert(CatProfiles.Display("糯米团")=="糯米团"&&CatProfiles.Short("糯米团")=="糯","Nuomi names");
 Assert(CatProfiles.Display("月咪")=="饮月咪"&&CatProfiles.Short("月咪")=="糯"&&
        CatProfiles.Prop("月咪")==CatProfiles.Prop("糯米团")&&CatProfiles.Prop("月咪")=="云鱼","Yue shares Nuomi's fish");
 Assert(CatProfiles.Display("薄荷猫")=="薄荷猫"&&CatProfiles.Short("薄荷猫")=="喵"&&
        CatProfiles.Prop("薄荷猫")=="蓝色药剂"&&CatTemplates.IsFoodArt("薄荷猫"),"mint names and potion");
 Assert(CatProfiles.Display("谐乐小喵")=="谐乐小喵"&&CatProfiles.Short("谐乐小喵")=="喵"&&
        CatProfiles.Prop("谐乐小喵")=="莓莓糕"&&CatTemplates.IsFoodArt("谐乐小喵"),"robin and berry cake");
 var robin=AppearanceLibrary.Builtin("谐乐小喵");
 var bareRobin=AppearanceLibrary.Borrow(robin,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(bareRobin["eyeStyle"]!.ToString()=="song"&&bareRobin["lilacTail"]!.GetValue<bool>()&&
        bareRobin["foodArt"]!.ToString()=="谐乐小喵","removing wings preserves coat and cake");
 foreach(var field in new[]{"songHalo","featherWings","starCape"})
  Assert(robin[field]!.GetValue<bool>()&&!AppearanceLibrary.Snapshot(bareRobin)[field]!.GetValue<bool>(),field+" removal");
 Assert(CatProfiles.Display("不死途")=="不死喵"&&CatProfiles.Short("不死途")=="喵"&&
        CatProfiles.Prop("不死途")=="香蕉"&&CatTemplates.IsFoodArt("不死途"),"ranger and banana");
 Assert(CatProfiles.Display("焦糖糕")=="焦糖糕"&&CatProfiles.Short("焦糖糕")=="糕"&&
        CatProfiles.Prop("焦糖糕")=="夜鱼"&&CatTemplates.IsFoodArt("焦糖糕"),"caramel and night fish");
 Assert(CatProfiles.Display("冰糕")=="冰糕"&&CatProfiles.Short("冰糕")=="糕"&&
        CatProfiles.Prop("冰糕")=="相机"&&CatTemplates.IsFoodArt("冰糕"),"March camera");
 var li=AppearanceLibrary.Builtin("璃花猫");
 Assert(CatProfiles.Short("璃花猫")=="璃"&&CatProfiles.Prop("璃花猫")=="琼实鸟串"&&
        CatTemplates.Food(AppearanceLayers.Freeze(li))=="璃花猫"&&CatTemplates.IsFoodArt("璃花猫"),"Li skewer");
 var bareLi=AppearanceLibrary.Borrow(li,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(!bareLi["liCrown"]!.GetValue<bool>()&&!bareLi["liBell"]!.GetValue<bool>()&&
        bareLi["blushStyle"]!.ToString()=="slash"&&bareLi["eyeStyle"]!.ToString()=="goldFlower","Li without accessories");
 CatTemplates.Apply(li,"元咪");
 Assert(li["liCrown"]==null&&li["liBell"]==null&&li["blushStyle"]==null,"reset Li details");
 var march=AppearanceLibrary.Builtin("冰糕");
 var bareMarch=AppearanceLibrary.Borrow(march,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(!bareMarch["iceFlower"]!.GetValue<bool>()&&bareMarch["whiteTip"]!.GetValue<bool>()&&
        bareMarch["foodArt"]!.ToString()=="冰糕","remove ice flower independently");
 var caramel=AppearanceLibrary.Builtin("焦糖糕");
 var plainCaramel=AppearanceLibrary.Borrow(caramel,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(plainCaramel["eyeStyle"]!.ToString()=="crimson"&&plainCaramel["foodArt"]!.ToString()=="焦糖糕","caramel without accessories");
 foreach(var key in new[]{"nightFlower","moonHook","petalCollar"})
  Assert(caramel[key]!.GetValue<bool>()&&!plainCaramel[key]!.GetValue<bool>(),key+" removal");
 var ranger=AppearanceLibrary.Builtin("不死途");
 Assert(ranger["foodArt"]!.ToString()=="不死途","default banana");
 var oldRanger=ranger.DeepClone().AsObject();
 oldRanger["foodArt"]="白酥";
 Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(oldRanger))=="不死途","upgrade ranger placeholder");
 oldRanger["foodChoice"]="白酥";
 Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(oldRanger))=="白酥","keep chosen white fish");
 Assert(ranger["brushTail"]==null&&ranger["whiteTip"]!.GetValue<bool>(),"ranger has a round pale cat tail");
 var bareRanger=AppearanceLibrary.Borrow(ranger,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(!bareRanger["rangerHat"]!.GetValue<bool>()&&!bareRanger["crescentCollar"]!.GetValue<bool>()&&
        bareRanger["whiteTip"]!.GetValue<bool>()&&bareRanger["faceStyle"]!.ToString()=="ranger","strip outfit only");
 var brushRanger=ranger.DeepClone().AsObject();
 brushRanger["brushTail"]=true;
 CatTemplates.Apply(brushRanger,"不死途");
 Assert(AppearanceLibrary.Same(brushRanger,ranger),"restore ranger cat tail");
 CatTemplates.Apply(brushRanger,"白酥");
 Assert(AppearanceLibrary.Same(brushRanger,AppearanceLibrary.Builtin("白酥")),"clear ranger details on preset change");
 var trialTail=AppearanceLibrary.Builtin("白酥");
 trialTail["brushTail"]=true;trialTail["whiteTip"]=true;
 var restoredTail=AppearanceLibrary.Borrow(trialTail,AppearanceLibrary.Builtin("白酥"),[6]);
 Assert(AppearanceLibrary.Same(restoredTail,AppearanceLibrary.Builtin("白酥")),"restore stock tail");
 var trialCopy=AppearanceLibrary.Borrow(restoredTail,trialTail,[6]);
 Assert(trialCopy["brushTail"]!.GetValue<bool>()&&trialCopy["whiteTip"]!.GetValue<bool>(),"borrow brush and marking");
 CatTemplates.Apply(trialCopy,"芝麻酥");
 Assert(!trialCopy.ContainsKey("brushTail")&&!trialCopy.ContainsKey("whiteTip"),"tail switches cleared by preset");
 var mint=AppearanceLibrary.Builtin("薄荷猫");
 var bareMint=AppearanceLibrary.Borrow(mint,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(bareMint["eyeStyle"]!.ToString()=="bicolor"&&bareMint["seafoamTail"]!.GetValue<bool>()&&
        bareMint["foodArt"]!.ToString()=="薄荷猫","outfit independent of eyes, coat and meal");
 foreach(var field in new[]{"starPatch","rubyDrop","starCollar","brassRing"})
  Assert(mint[field]!.GetValue<bool>()&&!AppearanceLibrary.Snapshot(bareMint)[field]!.GetValue<bool>(),field+" removal");
 var yue=AppearanceLibrary.Builtin("月咪");
 var nuomi=AppearanceLibrary.Builtin("糯米团");
 var teng=AppearanceLibrary.Builtin("腾咪");
 Assert(CatProfiles.Display("腾咪")=="腾荒咪"&&CatProfiles.Short("腾咪")=="糯"&&
        CatProfiles.Prop("腾咪")==CatProfiles.Prop("糯米团"),"Teng names and fish");
 foreach(var field in new[]{"furColor","irisColor","pupilColor","markColor","irisTop","gradientEyes","foodArt"})
  Assert(teng[field]!.ToString()==nuomi[field]!.ToString(),"Teng and Nuomi share "+field);
 Assert(teng["furColor"]!.ToString()==yue["furColor"]!.ToString()&&teng["eyeStyle"]!.ToString()=="nuomi"&&
        teng["padColor"]!.ToString()=="A9DAE9"&&!teng["wrapPaw"]!.GetValue<bool>(),"Teng palette");
 var dressed=AppearanceLibrary.Borrow(yue,teng,[7]);
 Assert(dressed["crownHorns"]!.GetValue<bool>()&&!dressed["dragonHorns"]!.GetValue<bool>()&&
        dressed["jadeTail"]!.GetValue<bool>()&&!dressed["cloudTail"]!.GetValue<bool>(),"separate outfit and tail");
 var horns=AppearanceLibrary.Borrow(nuomi,yue,[7]);
 Assert(horns["dragonHorns"]!.GetValue<bool>()&&horns["faceStyle"]!.ToString()=="nuomi"&&
        !horns["jadeTail"]!.GetValue<bool>(),"borrow horns independently");
 var noHorns=AppearanceLibrary.Borrow(yue,AppearanceLibrary.Builtin("白酥"),[7]);
 Assert(!AppearanceLibrary.Snapshot(noHorns)["dragonHorns"]!.GetValue<bool>()&&
        noHorns["jadeScales"]!.GetValue<bool>(),"removing horns preserves scales");
 var presetForm=AppearanceLibrary.Builtin("冰糕");
 foreach(var (name,face,eye,accessory) in new[]{
     ("魈","xiao","amber","jadeBeads"),("流浪者","wanderer","indigo","windCharm"),
     ("童话猫","wanderer","storybook","knotCharm"),("克猫猫","klein","ring","silkHat")})
 {
  CatTemplates.Apply(presetForm,name);
  Assert(CatProfiles.Display(name)==name&&presetForm["faceStyle"]!.ToString()==face&&
         presetForm["eyeStyle"]!.ToString()==eye&&presetForm["iceFlower"]==null,name+" appearance");
  Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(presetForm))=="白酥",name+" template meal");
  Assert(presetForm[accessory]!.GetValue<bool>()&&!AppearanceLibrary.Borrow(presetForm,
         AppearanceLibrary.Builtin("白酥"),[7])[accessory]!.GetValue<bool>(),name+" remove accessory");
  Assert((presetForm["whiteTip"]?.GetValue<bool>()==true)==(name!="克猫猫")&&
         presetForm["jadeStreak"]==null&&presetForm["indigoTail"]==null,name+" tail isolation");
  Assert((presetForm["windCharm"]!=null)==(name=="流浪者")&&(presetForm["knotCharm"]!=null)==(name=="童话猫")&&
         !presetForm["gradientEyes"]!.GetValue<bool>(),name+" independent pendant and flat eyes");
 }
 CatTemplates.Apply(presetForm,"白酥");
 Assert(presetForm["silkHat"]==null&&presetForm["jadeBeads"]==null&&presetForm["windCharm"]==null&&presetForm["knotCharm"]==null,"clear trio outfits");
 var stelle=AppearanceLibrary.Builtin("星");
 var honey=AppearanceLibrary.Builtin("蜂蜜猫");
 using(var dicePortrait=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Still.蜂蜜猫"))
  Assert(dicePortrait is {Length:>0},"embedded dice cat portrait");
 Assert(honey["pads"]!.GetValue<bool>()&&honey["padStyle"]!.ToString()=="four"&&honey["padColor"]!.ToString()=="F18A8D","honey paw pads");
 var borrowedPads=AppearanceLibrary.Borrow(AppearanceLibrary.Builtin("白酥"),honey,
     new[]{Array.FindIndex(AppearanceLibrary.Parts,p=>p.Name=="肉垫")});
 Assert(borrowedPads["padStyle"]!.ToString()=="four"&&borrowedPads["honeyScarf"]?.ToString()!="true","borrow pads only");
 CatTemplates.Apply(borrowedPads,"白酥");
 Assert(borrowedPads["padStyle"]==null&&!borrowedPads["pads"]!.GetValue<bool>(),"restore default paw pads");
 Assert(CatProfiles.Display("蜂蜜猫")=="骰子猫"&&CatProfiles.Short("蜂蜜猫")=="喵"&&
        CatProfiles.Prop("蜂蜜猫")=="菠萝鸡甜筒"&&
        CatTemplates.IsFoodArt("蜂蜜猫")&&honey["foodArt"]!.ToString()=="蜂蜜猫"&&
        CatTemplates.Food(AppearanceLayers.Freeze(honey))=="蜂蜜猫","dice cat and pineapple chicken cone");
 var oldHoney=honey.DeepClone().AsObject();
 oldHoney["foodArt"]="白酥";
 Assert(CatTemplates.Food(AppearanceLayers.Freeze(oldHoney))=="蜂蜜猫","upgrade honey placeholder");
 oldHoney["foodChoice"]="白酥";
 Assert(CatTemplates.Food(AppearanceLayers.Freeze(oldHoney))=="白酥","keep explicitly selected fish");
 var coneChoice=AppearanceLibrary.Builtin("白酥");
 coneChoice["foodChoice"]="蜂蜜猫";
 Assert(CatTemplates.Food(AppearanceLayers.Freeze(coneChoice))=="蜂蜜猫","cone available to other coats");
 Assert(honey["eyeStyle"]!.ToString()==""&&honey["eyeFill"]!.ToString()=="doubleRing","honey uses the base round eye");
 Assert(honey["eyeSize"]!.GetValue<double>()==.95&&honey["eyeWidth"]!.GetValue<double>()==.92&&
        honey["eyeSpacing"]!.GetValue<double>()==1.1058,"honey paired eye proportions");
 var switchedHoney=AppearanceLibrary.Builtin("蜂蜜猫");
 CatTemplates.Apply(switchedHoney,"白酥");
 Assert(switchedHoney["eyeSize"]==null&&switchedHoney["eyeWidth"]==null&&switchedHoney["eyeSpacing"]==null,"clear inherited eye proportions");
 foreach(var key in new[]{"faceStyle","earSize","innerEar","tailWidths","tailLength","brushTail"})
  Assert(honey[key]==null,"honey keeps template geometry "+key);
 Assert(honey["whiteEarTips"]!.GetValue<bool>()&&honey["honeyLeaf"]!.GetValue<bool>()&&honey["honeyScarf"]!.GetValue<bool>(),"honey eye and outfit");
 Assert(honey["earShape"]!.ToString()=="softPoint"&&honey["cheekFur"]!.ToString()=="single"&&
        honey["pawStyle"]!.ToString()=="softTint"&&honey["outerEyeCorner"]!.GetValue<bool>(),"honey details");
 var borrowedCorners=AppearanceLibrary.Borrow(AppearanceLibrary.Builtin("白酥"),honey,[3]);
 Assert(borrowedCorners["outerEyeCorner"]!.GetValue<bool>()&&borrowedCorners["earShape"]==null&&
        borrowedCorners["cheekFur"]==null&&borrowedCorners["eyeFill"]==null,"borrow eye detail alone");
 Assert(AppearanceCatalog.EyePreset(honey)["outerEyeCorner"]!.GetValue<bool>(),"export corner with eyes");
 CatTemplates.Apply(honey,"白酥");
 Assert(honey["outerEyeCorner"]==null&&honey["earShape"]==null&&honey["cheekFur"]==null&&honey["pawStyle"]==null,"reset skin details");
 Assert(honey["honeyLeaf"]==null&&honey["honeyScarf"]==null&&honey["forehead"]==null&&honey["whiteEarTips"]==null&&honey["eyeFill"]==null,"reset honey accessories");
 var caelus=AppearanceLibrary.Builtin("穹");
 Assert(stelle["eyeStyle"]!.ToString()=="stelle"&&caelus["eyeStyle"]!.ToString()=="caelus","trailblazer eyes");
 Assert(stelle["trailScarf"]!.GetValue<bool>()&&caelus["trailScarf"]!.GetValue<bool>(),"shared scarf");
 var swapped=AppearanceLibrary.Borrow(stelle,caelus,[3]);
 Assert(swapped["eyeStyle"]!.ToString()=="caelus"&&swapped["still"]!.ToString()=="星","borrow only eyes");
 foreach(var key in new[]{"preset","still","eyeStyle"}){stelle.Remove(key);caelus.Remove(key);}
 Assert(System.Text.Json.Nodes.JsonNode.DeepEquals(stelle,caelus),"trailblazers share every other feature");
 CatTemplates.Apply(stelle,"白酥");
 Assert(stelle["trailScarf"]==null,"remove trailblazer scarf");
 var blackPreset=AppearanceLibrary.Builtin("黑酥");
 Assert(CatProfiles.Display("黑酥")=="黑酥"&&blackPreset["still"]!.ToString()=="黑酥"&&
        blackPreset["irisColor"]!.ToString()=="F6BD43"&&blackPreset["eyeLineColor"]!.ToString()=="F6BD43",
        "independent black preset with gold eyes");
 var blackEyes=AppearanceLibrary.Borrow(AppearanceLibrary.Builtin("白酥"),blackPreset,[2]);
 Assert(blackEyes["eyeLineColor"]!.ToString()=="F6BD43"&&blackEyes["furColor"]!.ToString()=="FFFFFF","borrow only eye colors");
 CatTemplates.Apply(blackPreset,"白酥");
 Assert(blackPreset["eyeLineColor"]!.ToString()=="040507","eye line resets on preset change");
 foreach(var preset in CatTemplates.Names)
 {
  var draft=new System.Text.Json.Nodes.JsonObject();
  CatProfiles.Apply(draft,preset);
  var author=preset switch
  {
   "白酥" or "黑酥" or "芝麻酥" or "雪花酥"=>"兰源",
   "璃花猫"=>"NaHCO₃",
   _=>"初心丶CX"
  };
  Assert(CatProfiles.Authors(preset)==author,preset+" creator card");
  Assert(draft["authors"]![0]!.ToString()==author,preset+" author");
  Assert(draft["note"]!.ToString().EndsWith("角色体型源自“芝麻球促销（_半江离）”。"),preset+" credit");
  Assert(draft["usage"]!.ToString().Contains("专属动作：暂无。"),preset+" usage");
  draft["note"]="我的备注";
  CatProfiles.UpgradeStock(draft);
  Assert(draft["note"]!.ToString()=="我的备注",preset+" custom note");
 }
 // The embedded skeleton is also the upgrade source for older packages.
 using(var rig=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.CatRig")!)
 using(var doc=System.Text.Json.JsonDocument.Parse(rig))
 {
  CatPose Key(string name)=>CatPose.Read(doc.RootElement.GetProperty("poses").GetProperty(name));
  foreach(var clip in new[]{"炸毛","炸毛-立毛"})
  {
   var first=Key(clip+"·1");
   var track=new CatTransition();
   track.Sample(first,clip,150,0,0);
   var bristleTarget=Key(clip+"·2");
   var moved=track.Sample(bristleTarget,clip,150,90,240)!;
   Assert(Enumerable.Range(0,23).All(i=>moved.Joint(i)==first.Joint(i)),clip+" changed a non-tail joint");
   Assert(Enumerable.Range(23,7).Any(i=>moved.Joint(i)!=first.Joint(i)),clip+" lost tail motion");
  }
  var hold=Key("探头·1");
  foreach(var name in new[]{"探头摸摸头·1","探头摸摸头·3","探头宕机·2"})
  {
   var pose=Key(name);
   Assert(pose.Squash==1&&Enumerable.Range(6,4).All(i=>pose.Joint(i)==hold.Joint(i)),name+" changed the face");
  }
  var feeding=new CatTransition();
  var bite=Key("投食·2");
  feeding.Sample(Key("投食·1"),"投食",100,0,0);
  var approaching=feeding.Sample(bite,"投食",100,36,136)!;
  Assert(feeding.Moving&&approaching.Layers.Single(l=>l.Kind=="feed").Phase is >0 and <1,"meal approaches jaw");
  Assert(feeding.Sample(bite,"投食",100,90,190)!.Layers.Single(l=>l.Kind=="feed").Phase==1,"meal reaches jaw");
  Assert(bite.Layers.Single(l=>l.Kind=="feed").Phase==1,"shared bite key preserved");
  var player=new CatTransition();
  player.Sample(Key("idle"),"静坐",100,0,0);
  var reveal=player.Sample(Key("探头·4"),"探头中",75,0,100)!;
  Assert(reveal.Peek==1&&reveal.Mode=="探头中","ledge entry retained the previous body");
  player.Sample(Key("扒鱼·5"),"扒鱼",70,0,500);
  Assert(player.Sample(Key("扒鱼·6"),"扒鱼",70,0,570)!.Hang==1,"tug takeoff blended with grounded paws");
  Assert(player.Sample(Key("扒鱼·7"),"扒鱼",500,0,780)!.Flat==1,"tug impact retained airborne limbs");
 }
 {
  var catForm=new System.Text.Json.Nodes.JsonObject();
  CatTemplates.Apply(catForm,"元咪");
  catForm["furColor"]="FFF8EF";
  catForm["markColor"]="FAD9CE";
  catForm["headSize"]=1.1;
  var yuanUpdated=CatTemplates.Upgrade(System.Text.Json.JsonSerializer.SerializeToElement(catForm));
  Assert(yuanUpdated.GetProperty("furColor").GetString()=="FFFAF5"&&
         yuanUpdated.GetProperty("markColor").GetString()=="FFC9D3"&&
         yuanUpdated.GetProperty("headSize").GetDouble()==1.1,"元咪 palette C migration");
  catForm["markColor"]="FFBBBB";
  var yuanEdited=CatTemplates.Upgrade(System.Text.Json.JsonSerializer.SerializeToElement(catForm));
  Assert(yuanEdited.GetProperty("markColor").GetString()=="FFBBBB"&&
         yuanEdited.GetProperty("furColor").GetString()=="FFF8EF","preserve edited 元咪 colours");
  foreach(string meal in new[]{"白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵","萤绒绒","薄荷猫","谐乐小喵","不死途","焦糖糕","冰糕","璃花猫"})
  {
   catForm["foodChoice"]=meal;
   foreach(string profile in CatTemplates.Names)
   {
    CatTemplates.Apply(catForm,profile);
    Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(catForm))==meal,"food choice independent of preset");
   }
  }
  catForm.Remove("foodChoice");
  CatTemplates.Apply(catForm,"雪花酥");
  catForm["foodArt"]="芝麻酥";
  using(var snowArt=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Food.Snow"))
   Assert(snowArt is { Length:>0 },"embedded snow fish");
  Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(catForm))=="雪花酥","upgrade original snow fish");
  catForm["foodChoice"]="芝麻酥";
  Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(catForm))=="芝麻酥","keep selected sesame fish");
  catForm.Remove("foodChoice");
  var catDoc=System.Text.Json.Nodes.JsonNode.Parse("""{"modes":{"外出":{"frames":[{"res":"外出/白酥.png"}]}}}""")!.AsObject();
  Directory.CreateDirectory(Path.Combine(root,"外出"));
  foreach(string name in new[]{"元咪","糯米团","腾咪","月咪","腾咪","雪花酥","狼咪","咖啡喵","萤绒绒","薄荷猫","谐乐小喵","不死途","焦糖糕","冰糕","月咪","腾咪","糯米团","芝麻酥","元咪","白酥"})
  {
   CatTemplates.Apply(catForm,name);
   Assert((catForm["foodArt"]?.ToString()=="milk")==(name=="元咪"),"milk preset isolation");
   Assert((catForm["faceStyle"]?.ToString()=="yuan")==(name=="元咪"),"元咪 face isolation");
   Assert((catForm["faceStyle"]?.ToString()=="nuomi")==(name=="糯米团"),"糯米团 face isolation");
   Assert((catForm["bow"]?.GetValue<bool>()==true)==(name=="糯米团"),"bow isolation");
   Assert((catForm["faceStyle"]?.ToString()=="snow")==(name=="雪花酥"),"雪花酥 face isolation");
   Assert((catForm["faceStyle"]?.ToString()=="wolf")==(name=="狼咪"),"狼咪 face isolation");
   Assert((catForm["visor"]?.GetValue<bool>()==true)==(name=="狼咪"),"visor isolation");
   Assert((catForm["faceStyle"]?.ToString()=="coffee")==(name=="咖啡喵"),"咖啡喵 face isolation");
   foreach(string item in new[]{"shades","scarf"})
    Assert((catForm[item]?.GetValue<bool>()==true)==(name=="咖啡喵"),item+" isolation");
   Assert((catForm["faceStyle"]?.ToString()=="firefly")==(name=="萤绒绒"),"firefly face isolation");
   foreach(string item in new[]{"fireflyClip","goldRibbon"})
    Assert((catForm[item]?.GetValue<bool>()==true)==(name=="萤绒绒"),item+" isolation");
   Assert((catForm["earTag"]?.GetValue<bool>()==true)==(name=="雪花酥"),"ear tag isolation");
   Assert(catForm["wrapColor"]?.ToString()==(name=="雪花酥"?"DF4030":"FFFFFF"),"wrap colour "+name);
   if(name=="雪花酥")
    Assert(catForm["wrapPaw"]!.GetValue<bool>()&&catForm["wrapTail"]!.GetValue<bool>()&&
           !catForm["gradientEyes"]!.GetValue<bool>()&&catForm["pattern"]!.ToString()=="mask","snow coat");
   Assert((catForm["faceStyle"]?.ToString()=="yue")==(name=="月咪"),"Yue face isolation");
   foreach(string item in new[]{"dragonHorns","jadeTail","jadeScales","jadeEars"})
    Assert((catForm[item]?.GetValue<bool>()==true)==(name=="月咪"),item+" isolation");
   foreach(var field in new[]{"crownHorns","cloudEarring","tasselCollar","goldGuard","darkEars","cloudTail"})
    Assert((catForm[field]?.GetValue<bool>()==true)==(name=="腾咪"),field+" isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="nuomi")==(name=="腾咪"),"Teng eye style isolation");
   Assert((catForm["faceStyle"]?.ToString()=="mint")==(name=="薄荷猫"),"mint face isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="bicolor")==(name=="薄荷猫"),"bicolor eye isolation");
   foreach(var field in new[]{"starPatch","rubyDrop","starCollar","brassRing","seafoamTail"})
    Assert((catForm[field]?.GetValue<bool>()==true)==(name=="薄荷猫"),field+" isolation");
   Assert((catForm["faceStyle"]?.ToString()=="robin")==(name=="谐乐小喵"),"robin face isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="song")==(name=="谐乐小喵"),"song eye isolation");
   foreach(var field in new[]{"songHalo","featherWings","starCape","lilacTail"})
    Assert((catForm[field]?.GetValue<bool>()==true)==(name=="谐乐小喵"),field+" isolation");
   Assert((catForm["faceStyle"]?.ToString()=="caramel")==(name=="焦糖糕"),"caramel face isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="crimson")==(name=="焦糖糕"),"crimson eye isolation");
   foreach(var field in new[]{"nightFlower","moonHook","petalCollar"})
    Assert((catForm[field]?.GetValue<bool>()==true)==(name=="焦糖糕"),field+" isolation");
   Assert((catForm["faceStyle"]?.ToString()=="ranger")==(name=="不死途"),"ranger face isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="ranger")==(name=="不死途"),"ranger eye isolation");
   Assert((catForm["faceStyle"]?.ToString()=="march")==(name=="冰糕"),"March face isolation");
   Assert((catForm["eyeStyle"]?.ToString()=="marchStar")==(name=="冰糕"),"star eye isolation");
   Assert((catForm["iceFlower"]?.GetValue<bool>()==true)==(name=="冰糕"),"ice flower isolation");
   Assert((catForm["whiteTip"]?.GetValue<bool>()==true)==(name is "不死途" or "冰糕"),"pale tip isolation");
   foreach(var field in new[]{"rangerHat","crescentCollar"})
    Assert((catForm[field]?.GetValue<bool>()==true)==(name=="不死途"),field+" isolation");
   Assert(catForm["brushTail"]?.GetValue<bool>()!=true,"brush tail remains opt-in");
   var defaultFood=name switch{"元咪"=>"milk","月咪" or "腾咪"=>"糯米团",_=>name};
   Assert(CatTemplates.Food(System.Text.Json.JsonSerializer.SerializeToElement(catForm))==defaultFood,"default food "+name);
   Assert(catForm["still"]?.ToString()==name,"preset still identity");
   var asset="外出/"+name+".png";
   using(var stream=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Still."+name))
    Assert(stream is { Length:>0 },"embedded still "+name);
   if(name is not ("狼咪" or "咖啡喵" or "萤绒绒" or "月咪" or "腾咪" or "薄荷猫" or "谐乐小喵" or "不死途" or "焦糖糕" or "冰糕"))File.WriteAllText(Path.Combine(root,asset),"test");
   CatTemplates.SelectStill(catDoc,name,root);
   if(name is "狼咪" or "咖啡喵" or "萤绒绒" or "月咪" or "腾咪" or "薄荷猫" or "谐乐小喵" or "不死途" or "焦糖糕" or "冰糕")Assert(new FileInfo(Path.Combine(root,asset)).Length>0,"install missing still "+name);
   else Assert(File.ReadAllText(Path.Combine(root,asset))=="test","preserve existing still");
   Assert(catDoc["modes"]!["外出"]!["frames"]![0]!["res"]!.ToString()==asset,"switch home still");
  }
 }
 File.WriteAllText(Path.Combine(root,"a.png"),"test");
 File.WriteAllText(Path.Combine(root,"modes.jsonc"),"""
 {
 // real v1.12 schema
 "version":"1.12","id":"test","name":"Test","functions":{
 "standby":{"pool":{"modes":["bad","idle"]}},
 "touch":{"roll":{"modes":["flight"]}},
 "pat_head":{"pat_head":{"modes":["event"],"thinking":{"policy":"hold","pool":{"a":{"min":5,"max":5}}}}},
 "snap":{"pool":{"modes":["idle"]},"feed":{"lure":{"modes":["lure"]},"lure_fail":{"modes":["fail"]},"eat":{"modes":["eat"]}}},
 "feed":{"food":{"modes":["fish"]},"lure":{"modes":["lure"]},"lure_fail":{"modes":["fail"]},"eat":{"modes":["eat"]}},"menu":{"pool":["event","tail"]},
 "climb":{"leap":{"leap":{"modes":["flight"]},"landing":{"modes":["land"]}},"forage":{"move":{"modes":["walk"]}}}},
 "modes":{
 "bad":{"frames":[{"res":"../escape.png","delay":1}]},
 "idle":{"loopMode":"infinite","nextMode":"missing","frames":[{"res":"a.png","delay":10,"dx":2}]},
 "event":{"loopMode":"off","nextMode":"tail","frames":[{"res":"a.png","delay":[5,5]}]},
 "tail":{"loopMode":"timed","duration":{"min":12,"max":12},"finishCycle":true,"frames":[{"res":"a.png","delay":10}]},
 "flight":{"loopMode":"infinite","frames":[{"res":"a.png","delay":10}]},
 "land":{"loopMode":"off","frames":[{"res":"a.png","delay":100}]},
 "fish":{"loopMode":"infinite","frames":[{"res":"a.png","delay":10}]},
 "lure":{"loopMode":"infinite","frames":[{"res":"a.png","delay":10}]},
 "fail":{"loopMode":"off","frames":[{"res":"a.png","delay":20}]},
 "eat":{"loopMode":"off","frames":[{"res":"a.png","delay":30}]},
 "walk":{"loopMode":"infinite","frames":[{"res":"a.png","delay":10,"dx":8}]}
 },"thinkings":{"a":{"text":"hello"}}
 }
 """);
 var pack=RolePackage.Load(root);
 Assert(pack.Candidates("standby/pool").SequenceEqual(new[]{"idle"}),"optional invalid animation");
 var role=new RoleRuntime(pack,new Random(1));var second=new RoleRuntime(pack,new Random(2));
 Assert(role.Trigger("pat_head/pat_head"),"trigger");
 role.Advance(5);Assert(role.Animation.Mode.Id=="tail"&&role.FunctionPath=="pat_head/pat_head","chain context");
 Assert(role.CurrentThinking.Policy=="hold","thinking inheritance");
 role.Advance(19);Assert(role.Animation.Mode.Id=="tail","finish cycle");
 role.Advance(1);Assert(role.Animation.Mode.Id=="idle","resume standby");
 Assert(second.Animation.Mode.Id=="idle","independent cursor");
 role.SetEnvironment(true,PhysicalState.Free);
 Assert(role.TriggerMode("menu/pool","event")&&role.Snapped&&role.FunctionPath=="menu/pool"&&role.Animation.Mode.Id=="event","snapped named menu event");
 Assert(!role.TriggerMode("menu/pool","idle"),"menu rejects unbound animation");
 Assert(role.TriggerMode("menu/pool","tail")&&role.Animation.Mode.Id=="tail","array menu exact choice");
 var menuDraft=new PackageEditor(root);Assert(menuDraft.FunctionPaths().Contains("menu/pool")&&menuDraft.Function("menu/pool")["modes"]!.AsArray().Count==2,"array menu editor preserves bindings");
 Assert(!role.Trigger("pat_head/pat_head"),"normal event excluded when snapped");
 role.SetEnvironment(false,PhysicalState.Dragging);
 Assert(!role.TriggerMode("menu/pool","event"),"named menu physical lock");
 var cursor=new AnimationCursor(pack,"idle",new Random(1));int impulses=0;
 cursor.FrameEntered+=f=>impulses+=f.Dx;cursor.Advance(30);
 Assert(impulses==6&&!cursor.Ended,"loop impulses");
 var geometry=FrameGeometry.Calculate(1000,500,128,new Frame("a",new Interval(1,1),0,0,-1,null,"bottom","none"));
 Assert(geometry.Width==128&&geometry.Height==64&&geometry.Top==64&&geometry.AnchorY==128,"logical canvas geometry");
 var rotated=FrameGeometry.Calculate(1000,500,128,new Frame("a",new Interval(1,1),0,0,-1,10,"top","rotate90"));
 Assert(rotated.Width==64&&rotated.Height==128&&rotated.AnchorX==64&&rotated.AnchorY==118,"rotated geometry");
 Assert(pack.Modes["idle"].Frames[0].Align=="bottom"&&pack.Modes["event"].FinishCycle,"Android defaults");
 var t=new ThinkingTimeline(pack.Texts,new Random(1),new Interval(10,10));
 var cfg=new Thinking("cycle",new Dictionary<string,Interval>{{"a",new Interval(5,5)}});
 t.Apply(cfg);Assert(t.CurrentId=="a","first thinking");t.Advance(5);Assert(t.CurrentId==null,"rest phase");
 t.Advance(10);Assert(t.CurrentId=="a","cycle resumes");t.Apply(cfg with {Policy="hold"});t.Advance(100);Assert(t.CurrentId=="a","hold locks");
 var other=new ThinkingTimeline(pack.Texts,new Random(2),new Interval(10,10));var coordinator=new ThinkingCoordinator{Policy=ThinkingDisplayPolicy.Latest};coordinator.Add(t);coordinator.Add(other);other.Apply(cfg);
 Assert(t.CurrentId=="a"&&t.VisibleText==null&&other.VisibleText=="hello","cross-role display suppression only");
 coordinator.Policy=ThinkingDisplayPolicy.Overlap;Assert(t.VisibleText==null,"no interrupted replay on policy change");
 var sideBody=new PhysicsBody(new Point(5,50));sideBody.Grab();sideBody.Release(default,new Bounds(0,0,200,200));
 Assert(sideBody.SnappedEdge==Edge.Left&&sideBody.Position.X==0,"snap left");sideBody.Grab();Assert(sideBody.SnappedEdge==Edge.None,"pull out");
 sideBody.Release(new Point(1000,1000));sideBody.Reset(new Point(50,200),new Bounds(0,0,200,200));
 Assert(sideBody.State==PhysicalState.Free&&sideBody.SnappedEdge==Edge.None&&sideBody.Position.Y==200,"home reset");
 role.ResetToStandby();Assert(role.Physics==PhysicalState.Free&&role.FunctionPath=="standby/pool","role home reset");
 var body=new PhysicsBody(new Point(10,10));body.Grab();body.Release(default);
 for(int i=0;i<100&&body.State!=PhysicalState.Free;i++)body.Advance(.05,new Bounds(0,0,100,100));
 Assert(body.State==PhysicalState.Free&&body.Position.Y==100,"landing");
 Assert(SurfaceMotion.ToScreen(new Point(5,2),Edge.Left)==new Point(-2,5),"surface rotation");
 var wallBody=new PhysicsBody(new Point(50,100));
 Assert(wallBody.TryAttach(Edge.Bottom,new Bounds(0,0,100,100)),"ground attachment");
 Assert(!wallBody.TryAttach(Edge.Left,new Bounds(0,0,100,100)),"no teleport attachment");
 wallBody.MoveFrame(new Point(60,0),new Bounds(0,0,100,100));
 Assert(wallBody.TryAttach(Edge.Right,new Bounds(0,0,100,100))&&wallBody.Position==new Point(100,100),"corner switch");
 using var engine=new PetEngine(new RoleRuntime(pack,new Random(3)),new Bounds(0,0,100,100),128,new Point(50,100),new Random(4));
 engine.SetClimbing(true);engine.SetLeapEnabled(true);
 Assert(engine.Body.State==PhysicalState.Climbing&&engine.Role.Physics==PhysicalState.Climbing,"engine climbing state");
 Assert(!engine.TryStartLeap(Edge.Bottom),"reject launch wall");
 Assert(engine.TryStartLeap(Edge.Top)&&engine.Role.FunctionPath=="climb/leap/leap"&&engine.Body.State==PhysicalState.Flying,"leap physical entry");
 Assert(!engine.PatHead(),"interaction blocked during leap");
 for(int i=0;i<100&&engine.Body.State==PhysicalState.Flying;i++)engine.Step(5);
 Assert(engine.Body.State==PhysicalState.Climbing&&engine.Body.ClimbEdge==Edge.Top&&engine.Role.FunctionPath=="climb/leap/landing","landing interrupts infinite flight");
 engine.BeginDrag();Assert(engine.Body.State==PhysicalState.Dragging&&engine.Body.ClimbEdge==Edge.None,"drag interrupts climbing");
 engine.ReturnHome();Assert(engine.Body.Position.Y==100&&engine.Body.State==PhysicalState.Climbing,"home then attach");
 var noThrow=new PhysicsBody(new Point(50,20)){ThrowEnabled=false,SnapEnabled=false};
 noThrow.Grab();noThrow.Release(new Point(1000,1000),new Bounds(0,0,200,200));
 Assert(noThrow.State==PhysicalState.Free&&noThrow.Velocity==default,"disabled throw falls without rolling");
 noThrow.Advance(.1,new Bounds(0,0,200,200));Assert(noThrow.Position.Y>20,"gravity independent of throw");
 var route=PerimeterRoute.Calculate(new Bounds(0,0,400,200),new Point(100,200),Edge.Bottom,new Point(350,200));
 Assert(route.Direction==1&&route.Distance==250,"perimeter direction");
 using var feeder=new PetEngine(new RoleRuntime(pack,new Random(7)),new Bounds(0,0,400,200),100,new Point(50,200));
 using var eater=new PetEngine(new RoleRuntime(pack,new Random(8)),new Bounds(0,0,400,200),100,new Point(250,200));
 var world=new FoodWorld(new Random(9));world.Add(feeder);world.Add(eater);
 feeder.GrowOnFeed=true;feeder.FeedGrowth=10;
 var fish=world.Spawn(feeder,new Bounds(0,0,500,300),40,1000,false)!;
 var fish2=world.Spawn(feeder,new Bounds(0,0,500,300),40,1000,false)!;
 Assert(fish.Animation!=fish2.Animation,"independent food animation");
 world.Hold(fish);world.Move(fish,eater.Center);
 Assert(eater.IsLuring&&eater.Role.FunctionPath=="feed/lure","held food lure");
 world.Release(fish,new Point(0,0));
 Assert(eater.Role.FunctionPath=="feed/lure_fail"&&!eater.IsLuring,"miss event");
 eater.Role.Advance(20);world.Hold(fish);world.Move(fish,eater.Center);
 Assert(world.Release(fish,eater.Center)&&!world.Foods.Contains(fish),"food consumed");
 Assert(eater.Role.FunctionPath=="feed/eat"&&eater.DisplaySize==110&&feeder.DisplaySize==100,"cross-role grow and eat");
 world.Hold(fish2);eater.BeginDrag();world.UpdateInteractions();
 Assert(!eater.IsLuring,"drag cancels lure");
 eater.ReturnHome();world.Release(fish2,new Point(0,0),true);world.Advance(1000);
 Assert(world.Foods.Count==0,"expiry");
 eater.SetClimbing(true);eater.SetAutoForage(true);
 var target=world.Spawn(feeder,new Bounds(0,0,500,300),40,null,false)!;
 world.Hold(target);world.Move(target,new Point(450,290));world.Release(target,new Point(0,0),true);
 Assert(eater.ChooseForage!()&&eater.Foraging,"forage natural selection hook");
 var before=eater.Body.Position;eater.Step(10);Assert(eater.Body.Position!=before,"forage frame movement");
 world.Remove(feeder);Assert(world.Foods.Count==0&&!eater.Foraging,"owner recall clears owned food");
 world.Add(feeder);world.SetAutomatic(feeder,true,new Interval(100,100),()=>world.Spawn(feeder,new Bounds(0,0,500,300),40,null,false,1));
 world.Advance(99);Assert(world.Foods.Count==0,"spawn waits");world.Advance(1);Assert(world.Foods.Count==1,"scheduled spawn");
 world.Advance(100);Assert(world.Foods.Count==1,"spawn cap");world.SetAutomatic(feeder,false,new Interval(100,100),()=>null);Assert(world.Foods.Count==0,"stop clears owner food");
 var shaped=world.Spawn(feeder,new Bounds(0,0,500,300),40,null,true,3,_=>new FoodExtent(80,20))!;
 Assert(shaped.Width==80&&shaped.Height==20&&
  (shaped.Center.X==40||shaped.Center.X==460||shaped.Center.Y==10||shaped.Center.Y==290),"actual cropped edge bounds");
 world.Remove(shaped);
 eater.BeginDrag();eater.Body.SnapDistance=100;eater.EndDrag(default);
 Assert(eater.Role.Snapped,"snap for food");
 var snapFish=world.Spawn(feeder,new Bounds(0,0,500,300),40,null,false)!;
 var otherFish=world.Spawn(feeder,new Bounds(0,0,500,300),40,null,false)!;
 world.Hold(snapFish);Assert(eater.Role.FunctionPath=="snap/feed/lure","snap lure independent");
 world.Hold(otherFish);world.Release(snapFish,new Point(0,0),true);
 Assert(eater.IsLuring&&eater.Role.FunctionPath=="snap/feed/lure","one released while other held");
 world.Release(otherFish,new Point(0,0),allowConsume:false);
 Assert(eater.Role.FunctionPath=="snap/feed/lure_fail","last held release");
 world.Clear();
 eater.ReturnHome();eater.BeginDrag();eater.Body.SnapEnabled=false;eater.EndDrag(new Point(1000,-500));
 var oldVelocity=eater.Body.Velocity;eater.Grow(5);
 Assert(oldVelocity.Length>0&&eater.Body.Velocity==oldVelocity&&eater.Body.State==PhysicalState.Throwing,"resize preserves physics");
 var screens=new[]{new DesktopScreen("left",new Bounds(-1920,0,0,1080),new Bounds(-1920,0,0,1040),false),new DesktopScreen("primary",new Bounds(0,0,2560,1440),new Bounds(0,0,2560,1400),true)};
 Assert(DesktopGeometry.Nearest(screens,new Point(-100,50)).Id=="left","negative monitor origin");
 Assert(DesktopGeometry.Nearest(screens,new Point(200,100)).Id=="primary","monitor transition");
 Assert(DesktopGeometry.Fit(screens[0].Work,160,160)==new Bounds(-1920,0,-160,880),"physical work area");
 var area=new Bounds(-1000,0,0,800);
 var foot=new Point(80,120);
 Assert(AnchorGeometry.WindowBounds(area,160,foot,Edge.Bottom).Bottom==680,"anchor bottom overhang");
 var leftFoot=AnchorGeometry.Transform(foot,160,Edge.Left,1);
 Assert(leftFoot==new Point(40,80)&&AnchorGeometry.WindowBounds(area,160,leftFoot,Edge.Left).Left==-1040,"rotated left anchor");
 foreach(var side in SurfaceMotion.Sides)foreach(var face in new[]{-1,1})
 Assert(AnchorGeometry.Inverse(AnchorGeometry.Transform(new Point(40,70),160,side,face),160,side,face)==new Point(40,70),"inverse hit geometry");
 using var anchored=new PetEngine(new RoleRuntime(pack),new Bounds(0,0,800,600),128,new Point(200,200));
 anchored.SetActivityArea(new Bounds(0,0,800,600),_=>new FrameGeometry(0,0,128,128,64,96));
 var pos=anchored.Body.Position;anchored.RefreshGeometry();Assert(anchored.Body.Position==pos,"anchor no interior jump");
 anchored.ReturnHome();Assert(anchored.Body.Position.Y+anchored.AnchorOffset.Y==600,"home foot contact");
 anchored.Resize(160);Assert(anchored.Body.Position.Y+anchored.AnchorOffset.Y==600,"resized foot contact");
 var catalog=new RoleCatalog();var packEntry=new PackEntry(Guid.NewGuid(),"test","test");catalog.Packs.Add(packEntry);
 var firstRole=catalog.AddRole(packEntry.Id,"A");var anotherRole=catalog.AddRole(packEntry.Id,"B");
 catalog.Update(firstRole with{Settings=firstRole.Settings with{Count=3,Scale=2}});
 var catalogPath=Path.Combine(root,"catalog.json");catalog.Save(catalogPath);var restored=RoleCatalog.Load(catalogPath);
 Assert(restored.Roles.Count==2&&restored.Roles[0].Settings.Count==3&&restored.Roles[1].Settings.Count==1,"independent persistent roles");
 Assert(restored.Roles.All(x=>x.PackId==packEntry.Id),"shared pack references");
 var custom=new RoleSettings{FoodMinSeconds=80,FoodMaxSeconds=20,Gravity=-1,SnapEdges=(Edge)255,Scale=2,MaxScale=1}.Normalize();
 Assert(custom.FoodMaxSeconds==80&&custom.Gravity==0&&custom.SnapEdges==Edge.All&&custom.MaxScale>=custom.Scale,"settings normalization");
 catalog.Defaults=new RoleSettings{Count=4,Gravity=900};var future=catalog.AddRole(packEntry.Id,"future");
 Assert(future.Settings.Count==4&&future.Settings.Gravity==900&&catalog.Roles[0].Settings.Count==3,"defaults only new roles");
 var effective=new RoleSettings{Move=false,Throw=true}.Effective(pack);
 Assert(!effective.Move&&!effective.Throw,"movement switch is independent of animation pools");
  var raw=new RoleSettings{Move=true,ClickThrough=true,Feed=true,AutoFeed=true,Climb=true,Leap=true};
  var gates=new GlobalFeatureLimits{Move=false,ClickThrough=false,Feed=false,Climb=false,Leap=false};
  var globallyLimited=raw.Effective(pack,gates);
  Assert(!globallyLimited.Move&&!globallyLimited.ClickThrough&&!globallyLimited.Feed&&!globallyLimited.AutoFeed&&!globallyLimited.Climb&&!globallyLimited.Leap&&!globallyLimited.Forage&&!globallyLimited.Throw,"global limits restrict effective settings");
  Assert(raw.Move&&raw.ClickThrough&&raw.Feed&&raw.Climb&&raw.Leap,"global limits preserve raw role");
  Assert(raw.Effective(pack).Move&&raw.Effective(pack).ClickThrough&&raw.Effective(pack).Feed&&raw.Effective(pack).Leap,"releasing limits restores raw settings");
  Assert(!new RoleSettings{Feed=false,ClickThrough=false,Leap=false}.Effective(pack).Feed&&!new RoleSettings().Effective(pack).ClickThrough&&!new RoleSettings().Effective(pack).Leap,"allow never forces on");
  catalog.FeatureLimits=gates;catalog.Save(catalogPath);var gateRestore=RoleCatalog.Load(catalogPath);
  Assert(gateRestore.FeatureLimits==gates&&gateRestore.Roles[0].Settings.Move==catalog.Roles[0].Settings.Move&&gateRestore.Roles[0].Settings.Scale==catalog.Roles[0].Settings.Scale,"global settings persist separately");
  var stationary=new PetEngine(new RoleRuntime(pack),new Bounds(0,0,500,500),128,new Point(50,50));
  stationary.SetStaticStandby(true,allowFallback:true);var stoppedAt=stationary.Body.Position;stationary.Step(100);
  Assert(stationary.Role.StaticStandby&&!stationary.Body.MotionEnabled&&stationary.Body.Position==stoppedAt,"global stop even without static pool");
  stationary.SetStaticStandby(false);Assert(stationary.Body.MotionEnabled&&!stationary.Role.StaticStandby,"global stop release");
 var imported=ArchiveIO.Overlay(new RoleSettings{Gravity=900,Count=2},new System.Text.Json.Nodes.JsonObject{["Gravity"]="invalid",["Count"]=4,["unknown"]=true});
 Assert(imported.Gravity==900&&imported.Count==4,"partial settings overlay");
 var editor=new PackageEditor(root);var oldDoc=File.ReadAllText(Path.Combine(root,"modes.jsonc"));
 var oldMode="idle";editor.RenameMode(oldMode,"renamed");
 Assert(!editor.Modes.ContainsKey(oldMode)&&editor.Modes.ContainsKey("renamed"),"animation rename");
 Assert(!editor.FunctionPaths().SelectMany(p=>editor.Function(p)["modes"]!.AsArray()).Any(x=>x?.ToString()==oldMode),"rename references");
 editor.Save();Assert(RolePackage.Load(root).Modes.ContainsKey("renamed"),"editor save");
 editor.SetPool("standby/pool",Array.Empty<string>());bool rejected=false;
 editor.Save();Assert(RolePackage.Load(root).Candidates("standby/pool").Count==0,"optional standby mapping does not invalidate material");
 var archivePath=Path.Combine(root,"unsafe.zip");ArchiveIO.Zip(archivePath,z=>ArchiveIO.Text(z,"../escape.txt","bad"));
 rejected=false;try{ArchiveIO.Extract(archivePath,Path.Combine(root,"extract"));}catch(InvalidDataException){rejected=true;}Assert(rejected,"ZIP path traversal rejected");
 var regions=new[]{new ScreenRegion("L",new Bounds(-800,0,0,600),new Bounds(-800,0,0,560),new Bounds(-800,0,-100,460)),new ScreenRegion("R",new Bounds(0,0,800,600),new Bounds(0,0,800,560),new Bounds(0,0,700,460))};
 var anchor=new Point(50,100);
 var extended=ConnectedDesktop.Limits(regions,regions[0],new Point(-60,460),anchor,Edge.Bottom);
 Assert(extended.Right==-50,"open seam extends to anchor");
 var crossing=ConnectedDesktop.Project(regions,regions[0],new Point(-60,460),new Point(-40,460),anchor,Edge.Bottom);
 Assert(crossing.Region.Id=="R"&&crossing.Position.X==-40&&crossing.Position.Y==460,"walk across seam");
 var wrapped=ConnectedDesktop.Project(regions,regions[1],new Point(740,460),new Point(760,460),anchor,Edge.Bottom);
 Assert(wrapped.Region.Id=="L"&&wrapped.Position.X==-840,"horizontal wrap");
 var offsetRegions=new[]{regions[0],regions[1] with{Area=new Bounds(0,200,800,760),Full=new Bounds(0,200,800,800),Limits=new Bounds(0,200,700,660)}};
 Assert(!ConnectedDesktop.OpenEdges(offsetRegions,offsetRegions[0],new Point(-100,50),Edge.None).HasFlag(Edge.Right),"no crossing into missing screen space");
 var moving=new PhysicsBody(new Point(-60,100)){GravityEnabled=false,ThrowEnabled=true};moving.Grab();moving.GravityEnabled=true;moving.Release(new Point(1000,0));moving.GravityEnabled=false;
 var currentRegion=regions[0];moving.ProjectMotion=(from,next)=>{var tr=ConnectedDesktop.Project(regions,currentRegion,from,next,anchor,Edge.None);currentRegion=tr.Region;return new MotionProjection(tr.Position,tr.Limits);};
 moving.Advance(.03,regions[0].Limits);Assert(currentRegion.Id=="R"&&moving.Velocity.X==1000,"throw crosses without bounce");
 var typing=new TypingThinking();var typingConfig=new TypingSettings{Enabled=true,Seconds=5};typing.Restore("2026-11-17",10,"2026-11-17");var arbitration=new ThinkingCoordinator{Policy=ThinkingDisplayPolicy.Latest};var speaker=new ThinkingTimeline(pack.Texts,new Random(1));arbitration.Add(typing);arbitration.Add(speaker);
 typing.Press(0,"2026-11-17",typingConfig);Assert(typing.Today==11&&!typing.Suppressed&&typing.CurrentText!=null,"typing event");
 speaker.Apply(cfg);Assert(typing.Suppressed&&speaker.VisibleText!=null,"role interrupts typing");
 typing.Press(1000,"2026-11-17",typingConfig);Assert(!typing.Suppressed&&speaker.Suppressed&&typing.Today==12,"typing refresh interrupts role");
 typing.Advance(5999);Assert(typing.CurrentText!=null,"typing refresh extends duration");typing.Advance(6000);Assert(typing.CurrentText==null&&speaker.Suppressed,"no interrupted replay");
 typing.Press(62000,"2026-11-18",typingConfig);Assert(typing.Today==1&&typing.CurrentText!.Contains("1 次/分钟"),"rolling count and new day");
 typing.Stop();typing.Press(63000,"2026-11-18",typingConfig with{Enabled=false});Assert(typing.Today==1&&typing.CurrentText==null,"disabled no counting");
 Assert(new RoleSettings().ThoughtLocation==ThinkingLocation.BelowPet&&new TypingSettings() is {Enabled:true,Location:ThinkingLocation.TrayLeft},"thought defaults");
 var areasCheck=new ThinkingCoordinator{Policy=ThinkingDisplayPolicy.Latest};
 var underOne=new TypingThinking();var underTwo=new TypingThinking();var atTray=new TypingThinking();
 var whereOne=ThinkingLocation.BelowPet;
 areasCheck.Add(underOne,Guid.NewGuid(),()=>whereOne);
 areasCheck.Add(underTwo,Guid.NewGuid(),()=>ThinkingLocation.BelowPet);
 areasCheck.Add(atTray,location:()=>ThinkingLocation.TrayLeft);
 foreach(var itemSource in new[]{underOne,underTwo,atTray})itemSource.Press(0,"2026-11-17",typingConfig);
 Assert(!underOne.Suppressed&&!underTwo.Suppressed&&!atTray.Suppressed,"independent notifications");
 whereOne=ThinkingLocation.TrayLeft;areasCheck.Reconcile();
 Assert(underOne.Suppressed&&!underTwo.Suppressed&&!atTray.Suppressed,"only same location superseded");
 var layered=new ThinkingCoordinator{Policy=ThinkingDisplayPolicy.Overlap};var x1=new TypingThinking();var x2=new TypingThinking();var sameGroup=Guid.NewGuid();layered.Add(x1,sameGroup);layered.Add(x2,sameGroup);
 x1.Press(0,"2026-11-17",typingConfig);x2.Press(1,"2026-11-17",typingConfig);Assert(!x1.Suppressed&&!x2.Suppressed&&layered.Order(x2)>layered.Order(x1),"overlap ordering");
 layered.Policy=ThinkingDisplayPolicy.Latest;Assert(x1.Suppressed&&!x2.Suppressed,"latest one even same group");
 x1.Press(2,"2026-11-17",typingConfig);Assert(!x1.Suppressed&&x2.Suppressed,"latest refresh");
 layered.Policy=ThinkingDisplayPolicy.Overlap;Assert(x2.Suppressed,"overlap no revival");
 layered.Policy=ThinkingDisplayPolicy.None;x2.Press(3,"2026-11-17",typingConfig);Assert(x1.Suppressed&&x2.Suppressed,"global none");
 layered.Policy=ThinkingDisplayPolicy.Overlap;Assert(x1.Suppressed&&x2.Suppressed,"global resume no revival");
 x2.Press(4,"2026-11-17",typingConfig);Assert(!x2.Suppressed&&x1.Suppressed,"new event after resume");
 var paused=new ThinkingTimeline(pack.Texts,new Random(1));paused.Apply(cfg);paused.Enabled=false;paused.Advance(60000);Assert(paused.CurrentText==null&&paused.CurrentId==null,"disabled timeline stopped");paused.Enabled=true;Assert(paused.CurrentText==null,"resume cycle starts at rest");
 var randomConfig=new RandomSettings{Enabled=true,Items=RandomItems.VerticalGravity|RandomItems.HorizontalGravity,MinMinutes=1,MaxMinutes=1};var random=new Random(42);var baseSettings=new RoleSettings{Scale=1.4,GravityEdges=Edge.None};
 for(int i=0;i<100;i++){var v=randomConfig.Apply(baseSettings,random);Assert(v.Scale==baseSettings.Scale&&v.GravityEdges!=Edge.None&&!(v.GravityEdges.HasFlag(Edge.Top)&&v.GravityEdges.HasFlag(Edge.Bottom))&&!(v.GravityEdges.HasFlag(Edge.Left)&&v.GravityEdges.HasFlag(Edge.Right)),"random direction constraints");}
 var schedule=new RandomSchedule(random);var randomId=Guid.NewGuid();Assert(!schedule.Due(randomId,randomConfig,0)&&!schedule.Due(randomId,randomConfig,59999)&&schedule.Due(randomId,randomConfig,60000),"random schedule");
 Assert(!schedule.Due(randomId,randomConfig with{Enabled=false},120000)&&!schedule.Due(randomId,randomConfig,120000),"random disable and restart");
 var limited=SettingLimits.Clamp(new RoleSettings{Scale=2,Limits=new(){["Scale"]=new(.8,1.5)}});Assert(limited.Scale==1.5,"setting threshold clamps value");
 var habit=SettingLimits.ApplyGroup(new RoleSettings{Gravity=900,Count=3},limited with{Count=2},"显示与交互");Assert(habit.Count==2&&habit.Scale==1.5&&habit.Gravity==900&&habit.Limits.ContainsKey("Scale"),"habit group applies values and thresholds only");
 var styleLimited=SettingLimits.Clamp(new RoleSettings{ThoughtStyle=new ThinkingStyle{Size=30},Limits=new(){["ThoughtStyle.Size"]=new(12,20)}});Assert(styleLimited.ThoughtStyle.Size==20,"thought style threshold");
 var itemApplied=SettingLimits.ApplyItem(new RoleSettings{Count=5,Scale=2},limited,"Scale");Assert(itemApplied.Count==5&&itemApplied.Scale==1.5&&itemApplied.Limits.ContainsKey("Scale"),"single habit item");
 var styleApplied=SettingLimits.ApplyItem(new RoleSettings{ThoughtStyle=new ThinkingStyle{Alpha=.3}},styleLimited,"ThoughtStyle.Size");Assert(styleApplied.ThoughtStyle.Size==20&&styleApplied.ThoughtStyle.Alpha==.3,"nested habit item");
 var desktopSpace=new DesktopSpace(new[]{new Bounds(0,0,100,100),new Bounds(100,40,200,140)});
 Assert(desktopSpace.Contains(new Point(150,80))&&!desktopSpace.Contains(new Point(150,20)),"desktop union excludes gaps");
 var lowerEdge=desktopSpace.Nearest(new Point(90,100),Edge.Bottom)!.Value;
 var acrossCorner=desktopSpace.Walk(lowerEdge.Segment,lowerEdge.Position,-25);
 Assert(acrossCorner.Position==new Point(100,115)&&acrossCorner.Side==Edge.Left,"concave corner retains remaining motion");
 var aroundOuter=desktopSpace.Walk(lowerEdge.Segment,lowerEdge.Position,-65);
 Assert(aroundOuter.Position==new Point(115,140)&&aroundOuter.Side==Edge.Bottom,"convex corner crosses monitor");
 Assert(desktopSpace.Move(new Point(80,80),new Point(60,0)).Position==new Point(140,80),"seam is not wall");
 Assert(desktopSpace.Move(new Point(80,20),new Point(60,0)).Hit.HasFlag(Edge.Right),"missing screen is wall");
 var wrapSpace=new DesktopSpace(new[]{new Bounds(-100,0,100,100)});
 Assert(wrapSpace.Move(new Point(95,50),new Point(10,0),true).Position==new Point(-95,50),"independent horizontal wrap");
 var detachedSpace=new DesktopSpace(new[]{new Bounds(0,0,100,100),new Bounds(150,0,250,100)});
 var startContact=detachedSpace.Nearest(new Point(50,100),Edge.Bottom)!.Value;
 Assert(detachedSpace.Route(startContact.Segment,startContact.Position,new Point(200,95))==null,"unreachable separate contour excluded");
 for(int i=0;i<100;i++){var food=detachedSpace.SpawnEdge(startContact.Segment,10,10,false,new Random(i));Assert(food!=null&&food.Value.X<100,"food stays on reachable contour");}
 var wrapContact=wrapSpace.Nearest(new Point(0,100),Edge.Bottom)!.Value;
 for(int i=0;i<100;i++){var food=wrapSpace.SpawnEdge(wrapContact.Segment,10,10,true,new Random(i));Assert(food!=null&&food.Value.Y==95,"food excludes horizontal wrap openings and unreachable top");}
 var tiny=lowerEdge;for(int i=0;i<260;i++){var step=desktopSpace.Walk(tiny.Segment,tiny.Position,-.25);tiny=new BoundaryContact(step.Segment,step.Position,0);}Assert((tiny.Position-aroundOuter.Position).Length<.001,"fractional corner steps accumulate");
 var wrappedBottom=wrapSpace.Nearest(new Point(95,100),Edge.Bottom,wrap:true)!.Value;
 var wrappedStep=wrapSpace.Walk(wrappedBottom.Segment,wrappedBottom.Position,-10,true);
 Assert(wrappedStep.Position==new Point(-95,100)&&wrappedStep.Side==Edge.Bottom,"bottom contour crosses wrap instead of climbing open wall");
 var shortRoute=wrapSpace.Route(wrappedBottom.Segment,wrappedBottom.Position,new Point(-95,95),true);
 Assert(shortRoute.HasValue&&shortRoute.Value.Direction==-1&&shortRoute.Value.Distance==10,"forage uses wrapped shortest route");
 Assert(wrapSpace.Route(wrappedBottom.Segment,wrappedBottom.Position,new Point(0,5),true)==null,"top contour inaccessible from bottom with wrap");
 for(int i=0;i<100;i++){var food=wrapSpace.SpawnEdge(wrappedBottom.Segment,10,10,true,new Random(i));Assert(food!=null&&food.Value.Y==95,"wrapped food remains on reachable bottom contour");}
 var fractional=wrappedBottom;for(int i=0;i<40;i++){var step=wrapSpace.Walk(fractional.Segment,fractional.Position,-.25,true);fractional=new(step.Segment,step.Position,0);}
 Assert((fractional.Position-wrappedStep.Position).Length<.001,"fractional steps cross wrap seam");
 var steppedWrap=new DesktopSpace(new[]{new Bounds(0,0,100,100),new Bounds(100,40,200,140)});
 var steppedStart=steppedWrap.Nearest(new Point(5,100),Edge.Bottom,wrap:true)!.Value;
 var steppedAcross=steppedWrap.Walk(steppedStart.Segment,steppedStart.Position,10,true);
 Assert(steppedAcross.Position==new Point(200,105)&&steppedAcross.Side==Edge.Right,"partial wrap connects to real opposite step");
 var steppedRoute=steppedWrap.Route(steppedStart.Segment,steppedStart.Position,new Point(195,110),true);
 Assert(steppedRoute.HasValue&&steppedRoute.Value.Direction==1&&steppedRoute.Value.Distance==15,"partial wrap route follows opposite solid wall");
 var flightBody=new PhysicsBody(new Point(50,100));
 Assert(flightBody.BeginLeap(Edge.Top,new Point(50,0),new Bounds(0,0,100,100),100),"fixed direction launch");
 var initialVelocity=flightBody.Velocity;
 flightBody.MoveFrame(new Point(25,-10),new Bounds(0,0,100,100));
 flightBody.Advance(.1,new Bounds(0,0,100,100));
 Assert(flightBody.Position==new Point(75,80)&&flightBody.Velocity==initialVelocity,"flight displacement does not retarget");
 flightBody.MoveFrame(new Point(30,0),new Bounds(0,0,100,100));
 Assert(flightBody.Advance(0,new Bounds(0,0,100,100))&&flightBody.LastImpactEdge==Edge.Right,"frame collision lands on actual new edge");
 var directionCounts=new Dictionary<Edge,int>();
 var flatSpace=new DesktopSpace(new[]{new Bounds(0,0,100,100),new Bounds(100,0,200,100)});
 var rng=new Random(123);
 for(int i=0;i<3000;i++){var choice=flatSpace.LeapTarget(new Point(100,100),Edge.Bottom,null,false,rng);Assert(choice.HasValue,"reachable flight target");var side=choice!.Value.Side;directionCounts[side]=directionCounts.GetValueOrDefault(side)+1;}
 Assert(directionCounts.Count==3&&directionCounts.Values.All(n=>n>850&&n<1150),"uniform direction independent of segment subdivision");
 var blockedFlight=desktopSpace.Move(new Point(80,20),new Point(60,30),stopAtHit:true);
 Assert(blockedFlight.Hit==Edge.Right&&(blockedFlight.Position-new Point(100,30)).Length<.001,"flight stops at first physical collision");
 using var flyingInstance=new PetEngine(new RoleRuntime(pack,new Random(81)),new Bounds(0,0,500,500),128,new Point(180,372),new Random(82));
 using var idleInstance=new PetEngine(new RoleRuntime(pack,new Random(83)),new Bounds(0,0,500,500),128,new Point(240,372),new Random(84));
 var sharedDesktop=new DesktopSpace(new[]{new Bounds(0,0,500,500)});
 flyingInstance.SetDesktopSpace(sharedDesktop,false);idleInstance.SetDesktopSpace(sharedDesktop,false);
 flyingInstance.SetClimbing(true);flyingInstance.SetLeapEnabled(true);idleInstance.SetClimbing(true);
 var idleSize=idleInstance.DisplaySize;var idlePosition=idleInstance.Body.Position;var idleAnimation=idleInstance.Role.Animation;
 Assert(flyingInstance.TryStartLeap(Edge.Left)&&flyingInstance.Facing==-1,"desktop leap sets facing toward target");
 flyingInstance.Resize(96);flyingInstance.Step(20);
 Assert(idleInstance.DisplaySize==idleSize&&idleInstance.Body.Position==idlePosition&&idleInstance.Role.Animation==idleAnimation&&idleInstance.Body.State==PhysicalState.Climbing,"shared package and desktop do not share runtime state");
 for(int i=0;i<500&&flyingInstance.Body.State==PhysicalState.Flying;i++)flyingInstance.Step(5);
 Assert(flyingInstance.Body.ClimbEdge==Edge.Left&&flyingInstance.Role.FunctionPath=="climb/leap/landing"&&flyingInstance.LastFlightImpact==Edge.Left,"desktop landing preserves world contact and animation");
 Assert(!new RoleSettings().HorizontalWrap&&new RoleSettings().ScreenConnect,"screen defaults");
 Assert(new RoleSettings().Scale==1.4&&new RoleSettings().FoodScale==1.4,"Windows initial pet and food size");
 var invalidSize=new RoleSettings{Scale=double.NaN,FoodScale=double.NaN}.Normalize();Assert(invalidSize.Scale==1.4&&invalidSize.FoodScale==1.4,"Windows invalid size fallback");
 if(args.Length>0){var real=RolePackage.Load(args[0]);Assert(real.Version==RolePackage.ContractVersion&&real.Candidates("standby/pool").Count>0,"shared material template");var menuModes=real.Candidates("menu/pool");Assert(menuModes.Count>1,"Android menu pool");var menuRole=new RoleRuntime(real,new Random(7));foreach(var mode in menuModes){Assert(menuRole.TriggerMode("menu/pool",mode)&&menuRole.Animation.Mode.Id==mode,"exact Android menu mode "+mode);}Console.WriteLine($"Real template: {real.Modes.Count} modes, {real.Functions.Count} functions, {real.Warnings.Count} warnings");}
 if(args.Length>0)
 {
  WorkspaceTests.Run(root,args[0]);
  var rigEditor=new PackageEditor(Path.GetFullPath(Path.Combine(args[0],"..","baishu-rig")));
  var links=rigEditor.MotionLinks(rigEditor.Preview());
  IdleTests.Run(rigEditor.Preview());
  ProfileTests.Run(rigEditor.Preview());
  SharingTests.Run(rigEditor.Preview());
  EdgeTests.Run(rigEditor.Preview());
  Assert(!rigEditor.Preview().Modes.ContainsKey("猫猫拳")&&!links.Any(l=>l.Motion=="猫猫拳"),"paw strike is preview-only");
  var facing=CatPose.PawStrike(7000);
  var waiting=CatPose.PawBrace(7000);
  Assert(Enumerable.Range(0,CatPose.Count).All(j=>facing.Joint(j)==waiting.Joint(j)),"matched approach");
  foreach(int ms in new[]{8000,8750})
  {
   var attack=CatPose.PawStrike(ms);
   var guard=CatPose.PawBrace(ms);
   Assert(attack.Rearing==1&&attack.Eyes==null&&guard.Rearing==0&&guard.Eyes is {Left:"squeeze",Right:"squeeze"},"two distinct poses at contact");
   Assert(guard.Joint(5).Y>CatPose.PawBrace(ms-200).Joint(5).Y,"head dips on each tap");
  }
  Assert(CatPose.PawBrace(9100).Eyes!=null&&CatPose.PawBrace(CatPose.PawStrikeLength-1).Eyes==null,"open eyes after rising");

  Assert(links.Any(l=>l.Motion=="趴着"&&l.Entry=="扒鱼")&&links.Any(l=>l.Motion=="走动短距离"&&l.Entry=="落地"),"unrelated preset chains retained");
  Assert(links.Where(l=>l.Motion is "高兴" or "高兴-探头").Select(l=>l.Function).ToHashSet().SetEquals(new[]{"f_mouse_wheelUp","f019","f023","f028","f040","f_role_encounter","party_leap"}),"shared animation references including nearby greetings and party landing");
  Assert(!links.Any(l=>l.Motion=="生气"&&(l.Entry is "摇头" or "摸摸头")),"a normal pat must not end in anger");
 }
 foreach(var spec in SettingLimits.Specs)
 {
  var v=SettingLimits.FactoryValue(spec.Key);
  Assert(v>=spec.Min&&v<=spec.Max,"factory default: "+spec.Key);
 }
 Assert(SettingLimits.ResetValue(new RoleSettings{Limits=new(){["Gravity"]=new(100,900,600)}},"Gravity")==600,"custom reset value");
 Assert(CatProfiles.Short("狼咪")=="咪"&&CatProfiles.Display("狼咪")=="游戏糕手"&&CatProfiles.Prop("咖啡喵")=="游鱼","stable preset keys");
 Console.WriteLine("Core smoke tests passed.");
}
finally{Directory.Delete(root,true);}
