using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    public sealed partial class SkyrelayGame
    {
        sealed class Coast
        {
            public GameObject memory, cargo;
            public Renderer rock;
            public bool seen, shield, occupied, gust;
            public int orders;
        }

        readonly List<Mesh> islandMeshes = new();
        MaterialPropertyBlock islandTint;
        Coast[] coasts;
        Soundings fog;
        static readonly int Gust = Shader.PropertyToID("_Gust");
        static readonly int Relic = Shader.PropertyToID("_Relic");
        static readonly int ActiveSite = Shader.PropertyToID("_ActiveSite");

        void BuildArchipelagoArt()
        {
            islandTint ??= new MaterialPropertyBlock();
            var sculptor=new ArchipelagoMesh();
            coasts=new Coast[match.Towers.Count];
            if(match.HasWarFog) fog=new Soundings(towerRoot,match);
            for(int i=0;i<coasts.Length;i++)
            {
                var tower=match.Towers[i];
                if(tower.Port) continue;
                var view=towerViews[i];
                var root=view.Root.transform;
                var rock=root.Find(tower.Radius>=1.35f ? "Island" : "Islet");
                if(!rock) continue;
                var coast=coasts[i]=new Coast { rock=rock.GetComponent<Renderer>() };
                var seed=match.Mission*31+i*7;
                bool fort=view.Keep.name=="Citadel";
                int site=match.SiteAt(i);
                int climate=match.Mission==27 ? 5 : match.Map.region;
                sculptor.Island(climate,seed,fort,site);
                var mesh=sculptor.Finish("Headland "+i);
                islandMeshes.Add(mesh);
                rock.GetComponent<MeshFilter>().sharedMesh=mesh;
                rock.localScale=Vector3.one*tower.Radius;
                if(!fort)
                {
                    // Voyage creates the cottage and its roof separately. Keep them aligned.
                    Vector3 at=ArchipelagoMesh.Cottage(seed,false,0);
                    for(int part=0;part<2;part++)
                    {
                        Transform annex=root.Find(part==0 ? "Cottage" : "Tiles");
                        if(!annex) continue;
                        annex.gameObject.SetActive(seed%3!=0);
                        annex.localPosition=at*tower.Radius+Vector3.up*.033f;
                        annex.localScale=Vector3.one*(tower.Radius*(.204f+.023f*(seed%4)));
                        annex.localRotation=Quaternion.Euler(0,-23-(seed%5)*9,0);
                    }
                }
                Material glaze=coast.rock.sharedMaterial;
                if(match.RewardAt(i).HasValue)
                {
                    sculptor.Cargo(site==4);
                    var crate=sculptor.Finish("Chart chest");
                    islandMeshes.Add(crate);
                    coast.cargo=Visuals.MeshObject("Unclaimed",crate,rock,Vector3.zero,Vector3.one,glaze);
                    coast.cargo.SetActive(!match.RewardSpent(i));
                }
                if(fog!=null)
                {
                    // Reuse the bare coast. Never clone the keep, cargo, flag, badge or colliders.
                    coast.memory=Visuals.MeshObject("Remembered shore",mesh,towerRoot,
                        root.localPosition,Vector3.Scale(rock.localScale,new Vector3(.94f,.59f,.94f)),glaze);
                    islandTint.Clear();
                    islandTint.SetFloat(Relic,1);
                    coast.memory.GetComponent<Renderer>().SetPropertyBlock(islandTint);
                    coast.memory.SetActive(false);
                }
            }
        }

        void TickArchipelagoArt()
        {
            if(coasts==null) return;
            fog?.Draw(match,clock,voyage.Night);
            effects.SkyConditions(match);
            for(int i=0;i<coasts.Length;i++)
            {
                var coast=coasts[i];
                if(coast==null) continue;
                bool seen=match.VisibleTo(MatchModel.PlayerSide,i);
                if(coast.memory)
                {
                    bool remember=!seen && match.KnownTo(MatchModel.PlayerSide,i);
                    if(coast.memory.activeSelf!=remember) coast.memory.SetActive(remember);
                }
                if(!seen) { coast.seen=false; continue; }
                var tower=match.Towers[i];
                bool shield=tower.IronWallUntil>match.Time;
                bool occupied=tower.Owner!=0;
                if(coast.cargo && coast.cargo.activeSelf==match.RewardSpent(i))
                {
                    coast.cargo.SetActive(!match.RewardSpent(i));
                    if(coast.seen) effects.CargoLift(tower);
                }
                if(coast.seen && coast.shield && !shield) effects.Shatter(tower);
                if(coast.seen && coast.orders>tower.Dispatches && tower.Owner==MatchModel.PlayerSide)
                    effects.Depart(tower);
                bool gust=match.SiteAt(i)==3 && match.EventActive && (match.SkyEvent==1 || match.SkyEvent==3)
                    && (tower.Position-match.EventCenter).sqrMagnitude<=match.EventRadius*match.EventRadius;
                if(match.SiteAt(i)!=0 && (!coast.seen || occupied!=coast.occupied || coast.gust!=gust))
                {
                    islandTint.Clear();
                    islandTint.SetFloat(ActiveSite,occupied ? 1 : 0);
                    islandTint.SetFloat(Gust,gust ? 1 : 0);
                    coast.gust=gust;
                    coast.rock.SetPropertyBlock(islandTint);
                }
                coast.shield=shield;
                coast.orders=tower.Dispatches;
                coast.occupied=occupied;
                coast.seen=true;
            }
        }

        void ClearArchipelagoArt()
        {
            fog?.Dispose();
            fog=null;
            coasts=null;
            foreach(var mesh in islandMeshes) Deck.Release(mesh);
            islandMeshes.Clear();
            // Mesh objects belong to towerRoot and are removed by the same board teardown.
        }
    }
}
