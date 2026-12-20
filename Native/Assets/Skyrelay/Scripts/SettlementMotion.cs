using UnityEngine;

namespace Skyrelay
{
    // Bind to the original appearance at construction. A captured mill stays a mill.
    public sealed class SettlementMotion
    {
        readonly Transform moving, porter;
        readonly string appearance;
        readonly float phase;
        public SettlementMotion(Voyage voyage, Transform keep, int index)
        {
            phase=index*.96f;
            appearance=keep.name;
            switch (appearance)
            {
                case "Mill": moving=voyage.Part("Sails",keep,new Vector3(0,1.044f,-.525f),1); break;
                case "Foundry": moving=voyage.Part("Flywheel",keep,new Vector3(0,.605f,-.502f),1); break;
                case "Orrery": moving=voyage.Part("Polaris",keep,Vector3.up*1.17f,1); break;
                case "Bastion": moving=voyage.Part("Rampart",keep,Vector3.zero,1); break;
                case "Citadel": moving=voyage.Part("Steward",keep,Vector3.zero,.36f); break;
                case "Windport":
                    moving=voyage.Part("Ferry",keep,Vector3.zero,1);
                    porter=voyage.Part("Villager",keep,Vector3.zero,.39f);
                    break;
            }
            Draw(0);
        }
        public void Dye(Voyage voyage,int owner) => voyage.Dye(moving,owner);

        public void Draw(float time)
        {
            float t=time+phase;
            switch (appearance)
            {
                case "Mill":
                case "Foundry":
                    moving.localRotation=Quaternion.Euler(0,0,time*(appearance=="Mill"?61:-84)+phase*Mathf.Rad2Deg);
                    break;
                case "Orrery":
                    moving.localRotation=Quaternion.Euler(0,t*68,0);
                    moving.localPosition=Vector3.up*(1.17f+.078f*Mathf.Sin(t*2.1f));
                    break;
                case "Bastion":
                    moving.localRotation=Quaternion.Euler(0,61*Mathf.Sin(t*1.32f),0);
                    break;
                case "Citadel":
                    // Walk the free arc between the left house, drawbridge and market.
                    float a=.74f*Mathf.Sin(t*1.55f)-.32f;
                    Walk(moving,t*1.55f,.89f*Mathf.Sin(a),.018f,-.89f*Mathf.Cos(a),-a);
                    break;
                case "Windport":
                    moving.localPosition=new Vector3(3.156f,.05f+.13f*Mathf.Sin(time*1.75f),-1.691f-.09f*Mathf.Cos(time));
                    moving.localRotation=Quaternion.Euler(-5*Mathf.Cos(time),-2.23f,5*Mathf.Sin(time*1.82f));
                    float x=.08f+1.44f*Mathf.Sin(t*1.15f);
                    Walk(porter,t*1.15f,x,.072f+.52f*Mathf.Clamp01((.59f-x)/1.8f),-.73f,0);
                    break;
            }
        }
        static void Walk(Transform actor,float cycle,float x,float y,float z,float yaw)
        {
            float step=Mathf.Sin(cycle*9);
            float facing=Mathf.Clamp(Mathf.Cos(cycle)*4,-1,1);
            actor.localPosition=new Vector3(x,y+.027f*Mathf.Abs(step),z);
            actor.localRotation=Quaternion.Euler(0,yaw*Mathf.Rad2Deg+180-90*facing,step*9);
        }
    }
}
