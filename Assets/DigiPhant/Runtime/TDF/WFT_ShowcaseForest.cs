// WFT: public entry points to Isabel's forest pieces for the Winter Fairy Tale scene generator (editor code cannot see
// the internal ShowcaseFir). The generator builds the campfire maze in the real misty forest with these meshes and
// the ForestCanopy / FrostedSpruce look, so the in-world game (ShowcaseStageLayout.playInWorld) plays in her forest.
using UnityEngine;

namespace DigiPhant
{
    public static class WFT_ShowcaseForest
    {
        /// <summary>Isabel's frosted spruce (about 5 m), understory version or a silver birch.</summary>
        public static Mesh Fir(int seed, bool understory = false, bool birch = false) => new ShowcaseFir().Build(seed, understory, birch);

        /// <summary>A tall misty-forest spruce in metres (14.5-20 m); lod = the light distance version.</summary>
        public static Mesh TallSpruce(int seed, bool lod) => new ShowcaseFir().BuildTall(seed, lod);
    }
}
