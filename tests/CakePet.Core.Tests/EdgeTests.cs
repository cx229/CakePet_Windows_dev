using CakePet.Core;

internal static class EdgeTests
{
    private static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception("Edge: "+message);
    }

    public static void Run(RolePackage pack)
    {
        var walls=new Bounds(0,0,1200,800);
        Check(ThoughtPlacement.Beside(new(0,40,80,120),walls,50,240,3,Edge.Left)==new Point(83,0),"left wall column");
        Check(ThoughtPlacement.Beside(new(1120,600,1200,680),walls,50,240,3,Edge.Right)==new Point(1067,520),"right wall column");
        using(var pet=new PetEngine(new RoleRuntime(pack,new Random(83)),walls,120,new Point(200,200))){
            pet.SetDesktopSpace(new DesktopSpace([walls]),false);pet.SetClimbing(true);pet.Role.Initialize();
            var point=new Point(400,790);
            pet.BeginPointerDrag(point,point);pet.UpdatePlacement(point,0,220);
            Check(pet.Placement?.Snap!=true,"short pause should not pin");pet.UpdatePlacement(point,0,160);
            Check(pet.Placement?.Snap==true&&pet.Body.State==PhysicalState.Dragging,"preview keeps capture");
            // Even a fast first mouse sample must remember that the player pulled away.
            var mid=new Point(400,780);pet.DragPointerTo(mid,0);pet.UpdatePlacement(mid,1600,10);
            Check(pet.Placement?.Snap==true,"fast jitter keeps preview");
            var lifted=new Point(400,660);pet.DragPointerTo(lifted,0);pet.UpdatePlacement(lifted,20,320);
            Check(pet.Placement?.Snap==false,"pull back to place");
            pet.DragPointerTo(point,0);pet.UpdatePlacement(point,20,390);
            Check(pet.Placement?.Snap==true,"rearm snap");
            pet.EndDrag(default,point);Check(pet.Body.SnappedEdge==Edge.Bottom,"confirmed snap");
            pet.BeginPointerDrag(point,pet.AnchorWorld);pet.DragPointerTo(lifted,0);pet.UpdatePlacement(lifted,0,500);
            pet.EndDrag(default,lifted);
            Check(!pet.Role.Snapped&&pet.PlacementRest>0&&pet.Body.State!=PhysicalState.Throwing,"lift from pinned to rest");
            pet.BeginPointerDrag(point,pet.AnchorWorld);pet.DragPointerTo(new Point(600,400),0);pet.EndDrag(default);
            Check(pet.Body.State==PhysicalState.Free,"soft release");
        }
        var screen=new Bounds(-1920,-120,0,960);
        var body=new Bounds(-140,812,-40,912);
        Check(ThoughtPlacement.Follow(body,screen,260,40,8)==new Point(-260,920),"exact fit in taskbar");
        Check(ThoughtPlacement.Follow(body,screen,260,41,8)==new Point(-260,763),"one pixel overflow flips");
        Check(ThoughtPlacement.Follow(new(-1950,-130,-1850,-30),screen,180,32,8)==new Point(-1920,-22),"left clamp");
        var area=new Bounds(0,0,800,600);
        {
            var world=new FoodWorld(new Random(5));var space=new DesktopSpace([area]);
            PetEngine Create(string strategy){
                var runtime=new RoleRuntime(pack,new Random(11));
                var p=new PetEngine(runtime,area,100,new Point(350,500),new Random(6));
                p.SetDesktopSpace(space,false);world.Add(p);runtime.Initialize();p.ReturnHome();
                p.SetClimbing(true);p.SetAutoForage(true);p.ForageLeapProbability=1;p.ForageStrategy=strategy;
                return p;
            }
            using var leader=Create("smart");using var walker=Create("avoid");using var other=Create("avoid");
            using var free=Create("free");using var tracker=Create("smart");using var third=Create("smart");
            var target=new Point(400,20);
            Check(leader.StartForage(target)&&leader.ForageFlying,"first leap");
            Check(walker.StartForage(target)&&!walker.ForageFlying&&walker.Foraging,"occupied landing still walks");
            Check(other.StartForage(new Point(740,20))&&other.ForageFlying,"new landing independent of old flight");
            Check(free.StartForage(target)&&free.ForageFlying,"free strategy permits group jumping");
            Check(third.StartForage(target)&&third.Foraging&&!third.ForageFlying,"full landing switches to walking");
            tracker.SetForagePath("track");
            Check(tracker.StartForage(target)&&tracker.Foraging&&!tracker.ForageFlying,"tracking never reserves a landing");
        }
        foreach(var (wall,position) in new[]{
            (Edge.Top,new Point(400,20)),(Edge.Bottom,new Point(400,580)),
            (Edge.Left,new Point(20,300)),(Edge.Right,new Point(780,300))})
        foreach(var dt in new[]{16,100})
        {
            var world=new FoodWorld(new Random(42));
            var role=new RoleRuntime(pack,new Random(3));
            using var pet=new PetEngine(role,area,100,new Point(350,500),new Random(5));
            pet.SetDesktopSpace(new DesktopSpace([area]),false);
            world.Add(pet);role.Initialize();pet.ReturnHome();
            if(wall==Edge.Bottom)pet.OffsetInitialPosition(new Point(0,-600));
            pet.SetClimbing(true);pet.SetAutoForage(true);
            var food=world.Spawn(pet,area,40,null,false)!;
            world.Hold(food);world.Move(food,position);world.Release(food,position,allowConsume:false);
            int removed=0;
            world.Removed+=item=>{if(item==food)removed++;};
            pet.ForageLeapProbability=1;pet.LeapSpeed=dt==16?900:9000;
            Check(pet.ChooseForage!()&&pet.ForageFlying,$"launch {wall}: {pet.AnchorWorld} {pet.Body.State} {role.Animation.Mode.Id} can={pet.CanForage} protected={role.PresentationProtected}");
            bool claimedInFlight=false;
            for(int i=0;i<100&&pet.Body.State==PhysicalState.Flying;i++)
            {
                world.Advance(dt);pet.Step(dt);world.UpdateInteractions();
                if(pet.Body.State==PhysicalState.Flying&&removed!=0)
                {
                    claimedInFlight=true;
                    Check(role.Animation.Meal==null,"flight pose preserved");
                }
            }
            Check(pet.LastFlightImpact==wall&&removed==1&&role.Animation.Meal?.Id==food.Id,
                $"immediate landing meal {wall} dt={dt}, impact={pet.LastFlightImpact}, removed={removed}, pose={role.Animation.Mode.Id}");
            if(wall==Edge.Top&&dt==16)Check(claimedInFlight,"top food claimed before landing");
            var bite=role.Animation;
            world.UpdateInteractions();world.Advance(1);
            Check(removed==1&&role.Animation==bite,"meal delivered once");
        }
        // Move the target after takeoff. A single step crosses its entire height,
        // and neither endpoint nor the eventual landing overlaps it.
        foreach(var (x,held,hit) in new[]{(400,false,true),(451,false,false),(400,true,false)})
        {
            var world=new FoodWorld(new Random(43));
            var role=new RoleRuntime(pack,new Random(3));
            using var pet=new PetEngine(role,area,100,new Point(350,500),new Random(5));
            pet.SetDesktopSpace(new DesktopSpace([area]),false);
            world.Add(pet);role.Initialize();pet.ReturnHome();
            pet.SetClimbing(true);pet.SetAutoForage(true);
            pet.ForageLeapProbability=1;pet.LeapSpeed=4000;
            var food=world.Spawn(pet,area,40,null,false)!;
            world.Hold(food);world.Move(food,new Point(400,20));
            Check(pet.ChooseForage!()&&pet.ForageFlying,"launch toward held target");
            world.Move(food,new Point(x,350));
            if(!held)world.Release(food,food.Center,allowConsume:false);
            pet.Step(100);world.UpdateInteractions();
            Check(!pet.Contains(food.Center)&&pet.Body.State==PhysicalState.Flying,"crossed in one frame");
            Check(world.Foods.Contains(food)!=hit,$"swept contact x={x} held={held}");
            pet.Step(100);world.UpdateInteractions();
            Check((role.Animation.Meal?.Id==food.Id)==hit,"pending meal only on contact");
        }
        Console.WriteLine("Four-wall flight and screen-relative thought placement passed.");
    }
}
