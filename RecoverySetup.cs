using System;
using System.IO;
using System.Security.Principal;
using Microsoft.Win32;

class RecoverySetup {
    static int Main(string[] args){
        string app=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NetworkPulse.exe");
        if(!File.Exists(app))return 1;
        var sid=WindowsIdentity.GetCurrent().User.Value;
        try{
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            string taskName="NetworkPulse-Recovery-"+sid;
            if(args.Length>0 && args[0]=="--test"){
                dynamic existing=service.GetFolder("\\").GetTask(taskName);
                if(existing.Definition.Actions[1].Path!=app||existing.Definition.Actions[1].Arguments!="--recover")return 3;
                Console.WriteLine("Triggers: "+existing.Definition.Triggers.Count);
                existing.Run(null);
                System.Threading.Thread.Sleep(4000);
                Console.WriteLine("Task result: "+existing.LastTaskResult);
                return 0;
            }
            dynamic task=service.NewTask(0);
            task.RegistrationInfo.Description="Start Network Pulse if absent after this user unlocks Windows or the laptop resumes.";
            task.Principal.UserId=sid;
            task.Principal.LogonType=3;
            task.Settings.DisallowStartIfOnBatteries=false;
            task.Settings.StopIfGoingOnBatteries=false;
            task.Settings.ExecutionTimeLimit="PT0S";
            task.Settings.MultipleInstances=2;
            dynamic unlock=task.Triggers.Create(11);
            unlock.StateChange=8;unlock.UserId=sid;
            dynamic resume=task.Triggers.Create(0);
            resume.Subscription="<QueryList><Query Id='0' Path='System'><Select Path='System'>*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=107 or EventID=507)]]</Select></Query></QueryList>";
            dynamic action=task.Actions.Create(0);
            action.Path=app;action.Arguments="--recover";
            dynamic registered=service.GetFolder("\\").RegisterTaskDefinition(taskName,task,6,sid,null,3);
            Console.WriteLine("Registered recovery triggers: "+registered.Definition.Triggers.Count);
            using(var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
                var command="\""+app+"\" --signin";
                run.SetValue("NetworkPulse",command);
                if((string)run.GetValue("NetworkPulse")!=command)return 4;
                Console.WriteLine("Sign-in command verified");
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e.Message);return 2;}
    }
}
