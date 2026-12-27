using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;

namespace OpenSettlers.Import.HistoryEdition.Tables;

/// <summary>
/// Builds the <see cref="RuleTables"/> from the bytes of the install's <c>Siedler1.exe</c> (INV-0001): the original's
/// addresses and packed bytes stay here (ADR 0013). <see cref="Import(byte[])"/> finds each table by its address in the program,
/// through the section headers of the executable.
/// </summary>
static class ProgramTablesImporter
{
    /// <summary>The address of the object class table: 128 bytes, one for each object code (<c>0x41e640</c>).</summary>
    public const int ClassTableAddress = 0x41e640;

    /// <summary>The address of the start stock table: 5 rows of 26 bytes (<c>0x442e8a</c>).</summary>
    public const int StartStockAddress = 0x442e8a;

    /// <summary>The address of the step time table: 16-bit words, one for each step shape (<c>0x43f248</c>).</summary>
    public const int StepTimeAddress = 0x43f248;

    /// <summary>The address of the door speed table: one byte for each building type (<c>0x43c92b</c>).</summary>
    public const int DoorSpeedAddress = 0x43c92b;

    /// <summary>The address of the building size table: one byte for each building type 0 to 0x17, 0 a mine, 1 small, 2 large (<c>0x42d307</c>).</summary>
    public const int BuildingSizeAddress = 0x42d307;

    /// <summary>The address of the needs table: the planks and the stones, one byte each, for each building type 0 to 0x17 (<c>0x449f18</c>).</summary>
    public const int BuildingNeedsAddress = 0x449f18;

    /// <summary>The address of the table of scan windows: 16-bit words, one for each map size (<c>0x421d28</c>).</summary>
    public const int ScanWindowAddress = 0x421d28;

    /// <summary>
    /// The address of the figure bases (<c>0x4501a1</c>, 274 words up to the figure offsets): two 16-bit words for each value
    /// of the high byte of the figure word up to 0x88, the base of the figure and the base of the second figure (negative for
    /// none). The address is odd: the draw routine loads it at <see cref="FigureBaseLoadAddress"/> and reads the words
    /// unaligned. The waiting carrier's figure words (<see cref="IdleFigureAddress"/>) use the row 0x88, the last.
    /// </summary>
    public const int FigureBaseAddress = 0x4501a1;

    /// <summary>
    /// The address of the figure offsets (<c>0x4503c5</c>, 512 words): two 16-bit words for each value of the low byte of
    /// the figure word, what it adds to the figure and to the second figure. The address is odd, as the bases' is.
    /// </summary>
    public const int FigureOffsetAddress = 0x4503c5;

    /// <summary>The <c>lea esi, imm32</c> in the draw routine (<c>0x44fff3</c>) that loads <see cref="FigureBaseAddress"/>.</summary>
    public const int FigureBaseLoadAddress = 0x4500fb;

    /// <summary>The <c>lea esi, imm32</c> in the draw routine that loads <see cref="FigureOffsetAddress"/>.</summary>
    public const int FigureOffsetLoadAddress = 0x450128;

    /// <summary>
    /// The jump stubs of the figure handlers (<c>0x43f744</c>): 8 bytes for each job, <c>jmp rel32</c> to the job's
    /// handler, which adds the job's constant to the figure byte to make the figure word.
    /// </summary>
    public const int JobStubAddress = 0x43f744;

    /// <summary>The bytes of the stub of one job.</summary>
    public const int JobStubSize = 8;

    /// <summary>The number of job numbers, 0 to 31 (byte 0 of the settler's item, bits 2 to 6).</summary>
    public const int JobNumbers = 32;

    /// <summary>The handler of the woodcutter's figure (<c>0x43fb6b</c>, the target of the stub of job 5).</summary>
    public const int WoodcutterHandlerAddress = 0x43fb6b;

    /// <summary>The <c>add word [edi+8], imm16</c> of the handler for a figure byte from 0x80 (the felling).</summary>
    public const int WoodcutterCuttingAddress = 0x43fbe5;

    /// <summary>The <c>add word [edi+8], imm16</c> of the handler for the way back with the log (state 0x10, byte 13 0x80, byte 14 1).</summary>
    public const int WoodcutterCarryingAddress = 0x43fc0b;

    /// <summary>The <c>add word [edi+8], imm16</c> of the handler for any other figure byte below 0x80 (the walk).</summary>
    public const int WoodcutterWalkAddress = 0x43fc16;

    /// <summary>The handler of the stonecutter's figure (<c>0x43fcd8</c>, the target of the stub of job 7).</summary>
    public const int StonecutterHandlerAddress = 0x43fcd8;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80 (the stroke).</summary>
    public const int StonecutterCuttingAddress = 0x43fd2f;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for the way back with the stone (state 0x10, byte 13 0x80, byte 14 1).</summary>
    public const int StonecutterCarryingAddress = 0x43fd55;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for the step back off the heap (state 0x17, byte 13 2), which adds what the way back adds.</summary>
    public const int StonecutterStepBackAddress = 0x43fd72;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for any other figure byte below 0x80 (the walk).</summary>
    public const int StonecutterWalkAddress = 0x43fd7d;

    /// <summary>The handler of the forester's figure (<c>0x43fd88</c>, the target of the stub of job 8).</summary>
    public const int ForesterHandlerAddress = 0x43fd88;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80.</summary>
    public const int ForesterWorkAddress = 0x43fddf;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte below 0x80 (the walk).</summary>
    public const int ForesterWalkAddress = 0x43fdea;

    /// <summary>The handler of the farmer's figure (<c>0x44002b</c>, the target of the stub of job 14).</summary>
    public const int FarmerHandlerAddress = 0x44002b;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80 while he sows (byte 13 0).</summary>
    public const int FarmerSowAddress = 0x44003c;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80 while he harvests (byte 13 not 0).</summary>
    public const int FarmerHarvestAddress = 0x440097;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for the way back with the grain (byte 13 0x80, byte 14 1, state 0x10).</summary>
    public const int FarmerCarryingAddress = 0x4400bd;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for any other figure byte below 0x80 (the walk).</summary>
    public const int FarmerWalkAddress = 0x4400c8;

    /// <summary>The handler of the figure of the fisher (<c>0x43fed8</c>, the target of the stub of job 11).</summary>
    public const int FisherHandlerAddress = 0x43fed8;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80 where byte 14 is not 1 (no catch yet).</summary>
    public const int FisherHighAddress = 0x43ff0f;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for a figure byte from 0x80 where byte 14 is 1 (a fish caught).</summary>
    public const int FisherHighFacingAddress = 0x43ff1a;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for the way back with a fish (state 0x10, byte 13 0x80, byte 14 1).</summary>
    public const int FisherCarryingAddress = 0x43ff40;

    /// <summary>The <c>add word [edi+8], imm16</c> of that handler for any other figure byte below 0x80 (the walk).</summary>
    public const int FisherWalkAddress = 0x43ff4b;

    /// <summary>The handler of the builder's figure (<c>0x43faf4</c>, the target of the stub of job 3).</summary>
    public const int BuilderHandlerAddress = 0x43faf4;

    /// <summary>The <c>add word [edi+8], imm16</c> of the builder's handler for a figure byte from 0x80 (the blows).</summary>
    public const int BuilderWorkAddress = 0x43fb55;

    /// <summary>The <c>add word [edi+8], imm16</c> of the builder's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int BuilderWalkAddress = 0x43fb60;

    /// <summary>The handler of the digger's figure (<c>0x43fa87</c>, the target of the stub of job 2).</summary>
    public const int DiggerHandlerAddress = 0x43fa87;

    /// <summary>The figure handler of the knight of level 0 (<c>0x4404ab</c>); the handler of each later level lies <see cref="KnightHandlerSize"/> bytes on.</summary>
    public const int KnightHandlerAddress = 0x4404ab;

    /// <summary>The size of one knight level's figure handler.</summary>
    public const int KnightHandlerSize = 0x33;

    /// <summary>The offsets in a knight handler of the instructions that add to the figure word: for a figure byte from 0xc0 and for one below 0x80.</summary>
    public const int KnightHighOffset = 0x1d;
    public const int KnightWalkOffset = 0x28;

    /// <summary>The offset in a knight handler of the instruction that adds to the figure word for a figure byte from 0x80 below 0xc0: a fight's pose (after the call of <c>0x440611</c>).</summary>
    public const int KnightFightOffset = 0x12;

    /// <summary>The number of the dying figure's job, the state of the loser of a fight (<c>0x4322dd</c>); its figure stub lies in the table of <see cref="JobStubAddress"/>.</summary>
    public const int DyingJob = 27;

    /// <summary>The figure handler of the dying job (<c>0x4405aa</c>, the target of the stub of job 27).</summary>
    public const int DyingHandlerAddress = 0x4405aa;

    /// <summary>The <c>add word [edi+8], imm16</c> of the dying figure's handler, which every figure byte takes.</summary>
    public const int DyingAddAddress = 0x440606;

    /// <summary>The <c>add word [edi+8], imm16</c> of the digger's handler for a figure byte from 0x80.</summary>
    public const int DiggerHighAddress = 0x43fade;

    /// <summary>The <c>add word [edi+8], imm16</c> of the digger's handler for any other figure byte below 0x80 (his walk and his dig).</summary>
    public const int DiggerWalkAddress = 0x43fae9;

    /// <summary>
    /// The instructions of the large site's request for a digger (<c>0x42d52a</c>, in <c>0x42d328</c>): the same form as the builder's request
    /// (<see cref="BuilderRequestAddress"/>).
    /// </summary>
    public const int DiggerRequestAddress = 0x42d52a;

    /// <summary>The handler of the sawmiller's figure (<c>0x43fc21</c>, the target of the stub of job 6).</summary>
    public const int SawmillerHandlerAddress = 0x43fc21;

    /// <summary>The <c>add word [edi+8], imm16</c> of the sawmiller's handler for a figure byte from 0x80 (the saw).</summary>
    public const int SawmillerSawAddress = 0x43fca5;

    /// <summary>The <c>add word [edi+8], imm16</c> of the sawmiller's handler for the step that takes the plank out (state 5, byte 15 0xd).</summary>
    public const int SawmillerCarryingAddress = 0x43fcc2;

    /// <summary>The <c>add word [edi+8], imm16</c> of the sawmiller's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int SawmillerWalkAddress = 0x43fccd;

    /// <summary>The handler of the boat builder's figure (<c>0x440151</c>, the target of the stub of job 17).</summary>
    public const int BoatBuilderHandlerAddress = 0x440151;

    /// <summary>The <c>add word [edi+8], imm16</c> of the boat builder's handler for a figure byte from 0x80 (the work).</summary>
    public const int BoatBuilderWorkAddress = 0x4401ae;

    /// <summary>The <c>add word [edi+8], imm16</c> of the boat builder's handler for the step that takes a good out (state 5, byte 15 0xd).</summary>
    public const int BoatBuilderCarryingAddress = 0x4401cb;

    /// <summary>The <c>add word [edi+8], imm16</c> of the boat builder's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int BoatBuilderWalkAddress = 0x4401d6;

    /// <summary>The handler of the boatman's figure (<c>0x43f92f</c>, the target of the stub of job 1).</summary>
    public const int BoatmanHandlerAddress = 0x43f92f;

    /// <summary>The <c>add word [edi+8], imm16</c> of the boatman's handler for a settler on land.</summary>
    public const int BoatmanLandAddress = 0x43f952;

    /// <summary>The <c>add word [edi+8], imm16</c> of the boatman's handler for an empty boat.</summary>
    public const int BoatmanRowsAddress = 0x43fa7c;

    /// <summary>The <c>lea esi, imm32</c> of the boatman's handler that loads <see cref="BoatmanCarriedAddress"/>.</summary>
    public const int BoatmanCarriedLoadAddress = 0x43f9f0;

    /// <summary>
    /// The address of the figure words of the goods a boatman rows with (<c>0x43f4f7</c>): 27 words, one for each good, as
    /// the carrier's table holds (<see cref="CarriedFigureAddress"/>).
    /// </summary>
    public const int BoatmanCarriedAddress = 0x43f4f7;

    /// <summary>The handler of the miller's figure (<c>0x4400d3</c>, the target of the stub of job 15).</summary>
    public const int MillerHandlerAddress = 0x4400d3;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miller's handler for a figure byte from 0x80 (the grinding).</summary>
    public const int MillerGrindAddress = 0x4400df;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miller's handler for the step that takes the flour out (state 5, byte 15 0xd).</summary>
    public const int MillerCarryingAddress = 0x4400fc;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miller's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int MillerWalkAddress = 0x440107;

    /// <summary>The handler of the figure of job 9 (miner, <c>0x43fdf5</c>, the target of the stub of job 9).</summary>
    public const int MinerHandlerAddress = 0x43fdf5;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for a figure byte from 0x80 (the work's frames).</summary>
    public const int MinerWorkAddress = 0x43fdfc;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for a figure byte below 0x80 with nothing carried (the walk).</summary>
    public const int MinerWalkAddress = 0x43fe7a;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for a stone in his hands (the byte 13 of state 0x1d, or byte 11 of the step out, 10).</summary>
    public const int MinerStoneAddress = 0x43fe23;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for iron ore (good 11).</summary>
    public const int MinerIronOreAddress = 0x43fe34;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for coal (good 13).</summary>
    public const int MinerCoalAddress = 0x43fe45;

    /// <summary>The <c>add word [edi+8], imm16</c> of the miner's handler for any other good: gold ore.</summary>
    public const int MinerGoldOreAddress = 0x43fe50;

    /// <summary>The handler of the figure of job 10 (smelterworker, <c>0x43fe85</c>, the target of the stub of job 10).</summary>
    public const int SmelterWorkerHandlerAddress = 0x43fe85;

    /// <summary>The <c>add word [edi+8], imm16</c> of the smelterworker's handler for a figure byte from 0x80 (the work's frames).</summary>
    public const int SmelterWorkerWorkAddress = 0x43fe91;

    /// <summary>The <c>add word [edi+8], imm16</c> of the smelterworker's handler for a figure byte below 0x80 with nothing carried (the walk).</summary>
    public const int SmelterWorkerWalkAddress = 0x43fecd;

    /// <summary>The handler of the figure of job 18 (toolmaker, <c>0x4401e1</c>, the target of the stub of job 18).</summary>
    public const int ToolmakerHandlerAddress = 0x4401e1;

    /// <summary>The <c>add word [edi+8], imm16</c> of the toolmaker's handler for a figure byte from 0x80 (the work's frames).</summary>
    public const int ToolmakerWorkAddress = 0x440280;

    /// <summary>The <c>add word [edi+8], imm16</c> of the toolmaker's handler for a figure byte below 0x80 with nothing carried (the walk).</summary>
    public const int ToolmakerWalkAddress = 0x440341;

    /// <summary>The handler of the figure of job 19 (weaponsmith, <c>0x44034c</c>, the target of the stub of job 19).</summary>
    public const int WeaponsmithHandlerAddress = 0x44034c;

    /// <summary>The <c>add word [edi+8], imm16</c> of the weaponsmith's handler for a figure byte from 0x80 (the work's frames).</summary>
    public const int WeaponsmithWorkAddress = 0x4403a8;

    /// <summary>The <c>add word [edi+8], imm16</c> of the weaponsmith's handler for a figure byte below 0x80 with nothing carried (the walk).</summary>
    public const int WeaponsmithWalkAddress = 0x4403ea;

    /// <summary>The handler of the figure of job 20 (geologist, <c>0x4403f5</c>, the target of the stub of job 20).</summary>
    public const int GeologistHandlerAddress = 0x4403f5;

    /// <summary>The <c>add word [edi+8], imm16</c> of the geologist's handler for a figure byte from 0x80 (the work's frames).</summary>
    public const int GeologistWorkAddress = 0x440495;

    /// <summary>The <c>add word [edi+8], imm16</c> of the geologist's handler for a figure byte below 0x80 with nothing carried (the walk).</summary>
    public const int GeologistWalkAddress = 0x4404a0;

    /// <summary>
    /// The request the geologist's click makes (<c>0x42bdd6</c>): the job 20 and the hammer's tool word, loaded as a handler loads its
    /// request, before it enters the worker request at <c>0x42be14</c> (<c>docs/rules/geologist.md</c>).
    /// </summary>
    public const int GeologistRequestAddress = 0x42bdd6;

    /// <summary>The handler of the baker's figure (<c>0x440112</c>, the target of the stub of job 16).</summary>
    public const int BakerHandlerAddress = 0x440112;

    /// <summary>The <c>add word [edi+8], imm16</c> of the baker's handler for a figure byte from 0x80 (the baking).</summary>
    public const int BakerBakeAddress = 0x44011e;

    /// <summary>The <c>add word [edi+8], imm16</c> of the baker's handler for the step that takes the bread out (state 5, byte 15 0xd).</summary>
    public const int BakerCarryingAddress = 0x44013b;

    /// <summary>The <c>add word [edi+8], imm16</c> of the baker's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int BakerWalkAddress = 0x440146;

    /// <summary>The handler of the butcher's figure (<c>0x43ff90</c>, the target of the stub of job 13).</summary>
    public const int ButcherHandlerAddress = 0x43ff90;

    /// <summary>The <c>add word [edi+8], imm16</c> of the butcher's handler for a figure byte from 0x80 (the work).</summary>
    public const int ButcherWorkAddress = 0x43fff8;

    /// <summary>The <c>add word [edi+8], imm16</c> of the butcher's handler for the step that takes the meat out (state 5, byte 15 0xd).</summary>
    public const int ButcherCarryingAddress = 0x440015;

    /// <summary>The <c>add word [edi+8], imm16</c> of the butcher's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int ButcherWalkAddress = 0x440020;

    /// <summary>The handler of the pig farmer's figure (<c>0x43ff56</c>, the target of the stub of job 12).</summary>
    public const int PigFarmerHandlerAddress = 0x43ff56;

    /// <summary>The <c>add word [edi+8], imm16</c> of the pig farmer's handler for a figure byte from 0x80 (the work).</summary>
    public const int PigFarmerWorkAddress = 0x43ff5d;

    /// <summary>The <c>add word [edi+8], imm16</c> of the pig farmer's handler for the step that takes the pig out (state 5, byte 15 0xd).</summary>
    public const int PigFarmerCarryingAddress = 0x43ff7a;

    /// <summary>The <c>add word [edi+8], imm16</c> of the pig farmer's handler for any other figure byte below 0x80 (the walk).</summary>
    public const int PigFarmerWalkAddress = 0x43ff85;

    /// <summary>
    /// The table of eight 16-bit words that the pig farmer's work (state <c>0x25</c>) reads at the index of the pigs the pig farm holds
    /// (<c>0x433684</c>, the end of the routine): the draw below which another pig grows.
    /// </summary>
    public const int PigGrowthAddress = 0x433684;

    /// <summary>The words of the pig growth table.</summary>
    public const int PigGrowthCount = 8;

    /// <summary>The bytes of <c>add word [edi+8], imm16</c> before the immediate.</summary>
    static readonly byte[] AddFigureWord = [0x66, 0x81, 0x47, 0x08];

    /// <summary>
    /// The address of the carried goods' figure words: 27 words, one for each good (<c>0x43f4b7</c>). The carrier's draw
    /// handler (<c>0x43f8ae</c>) loads this address at <c>0x43f904</c> and adds the word at 2 * good to the figure word
    /// (<c>docs/rules/goods.md</c>). The high byte of a word is the row of the figure bases, so the log's <c>0x1400</c>
    /// puts the figure byte in the row <c>0x14</c> (confirmed by the draw run of <c>settler-draws.txt</c>, the carrier carrying a log).
    /// </summary>
    public const int CarriedFigureAddress = 0x43f4b7;

    /// <summary>
    /// The address of the frame rows: one signed byte for each frame of a settler (<c>0x43f402</c>), 181 of them up to the carried
    /// goods' table. The record builder (<c>0x43f537</c>) adds the byte of the settler's frame to the row of the view whose list
    /// takes the settler's record, so the figure is drawn before or after the settlers of the row above or below
    /// (<c>docs/rules/settlers.md</c>).
    /// </summary>
    public const int FrameRowAddress = 0x43f402;

    /// <summary>
    /// The address of the waiting carriers' phases: 16 words (<c>0x44d87d</c>). The tile pass's figure routine (<c>0x44d77e</c>)
    /// picks one by bits 2 to 5 of the address of the node's record (<c>docs/rules/carriers.md</c>, "Drawing").
    /// </summary>
    public const int IdlePhaseAddress = 0x44d87d;

    /// <summary>
    /// The address of the waiting carriers' figure words: 128 words (<c>0x44d89d</c>), picked by the phase plus the clock,
    /// shifted right 3 (<c>0x44d77e</c>).
    /// </summary>
    public const int IdleFigureAddress = 0x44d89d;

    /// <summary>
    /// The address of the waiting carriers' offsets: two signed bytes, x then y, for each value of the low six bits of the
    /// node's flag byte, its road directions (<c>0x674923</c>, read by <c>0x44d77e</c>).
    /// </summary>
    public const int IdleOffsetAddress = 0x674923;

    /// <summary>The address of the table that gives a lost good the byte of its destination's fill it counts against (<c>0x462d6d</c>).</summary>
    public const int GoodKindAddress = 0x462d6d;

    /// <summary>The address of the table of the carriers a road of each length class holds at most (<c>0x462acd</c>).</summary>
    public const int RoadCapacityAddress = 0x462acd;

    /// <summary>The address of the walk rows: 8 bytes for each row of the free walk's direction choice (<c>0x4388ff</c>).</summary>
    public const int WalkRowAddress = 0x4388ff;

    /// <summary>
    /// The address of the routine that writes the default transport priorities into a player's block at a new game
    /// (<c>0x445570</c>, called by <c>0x42055e</c>): one <c>mov al, imm8</c> and its store for each good 1 to 26.
    /// </summary>
    public const int TransportPriorityAddress = 0x445570;

    /// <summary>
    /// The address of the routine that writes the player's order of the goods into its block (<c>0x445643</c>, called by <c>0x42055e</c>): the
    /// same steps as <see cref="TransportPriorityAddress"/> for the goods 1 to 26, the rank of good g at the immediate of step g - 1. An emptying
    /// storage sends its goods out by it.
    /// </summary>
    public const int GoodsOrderAddress = 0x445643;

    /// <summary>
    /// The address of the good class table: two bytes for each good 0 to 31, a class and the offset of a request word (<c>0x464117</c>,
    /// read by the flag pass at <c>0x46440e</c> and <c>0x4644ab</c>); a class with its high bit set sends the good to storage at once.
    /// </summary>
    public const int GoodClassAddress = 0x464117;

    /// <summary>
    /// The addresses of the three orders in which a storage hands its goods out, each a list of steps of three words (the request
    /// word's offset, the class, and the stock word's offset or -1) that a negative word ends (<c>0x42a313</c>, <c>0x42a35d</c>,
    /// <c>0x42a3a7</c>, read by the phase routine at <c>0x42965c</c>).
    /// </summary>
    public static readonly int[] DistributionAddresses = [0x42a313, 0x42a35d, 0x42a3a7];

    /// <summary>
    /// The instructions of the building under construction's request for a builder (<c>0x42d5fc</c>, in <c>0x42d55f</c>): <c>mov eax, job</c> and
    /// <c>mov [edi], eax</c>, <c>mov eax, tool</c> and <c>mov [edi+0x18], eax</c>, <c>mov eax, tool2</c> and <c>mov [edi+0x1c], eax</c> before the call
    /// of <c>0x42be63</c>. A tool is the offset of the stock word in the storage item (from +4), which is twice the good's number; the second is 0
    /// for a builder.
    /// </summary>
    public const int BuilderRequestAddress = 0x42d5fc;

    /// <summary>
    /// The entries below are the same instructions in the handlers of the types that ask for a worker. The handlers are
    /// the woodcutter's (<c>0x42d945</c>), the stonecutter's (<c>0x42d987</c>), the forester's (<c>0x42d9c9</c>), and
    /// the sawmill's (<c>0x42da0b</c>). Then come the fisher's (<c>0x42e0b8</c>), the farm's (<c>0x42e25e</c>), the
    /// butcher's (<c>0x42e1b3</c>), the pig farm's (<c>0x42e0fa</c>), the mill's (<c>0x42e2a0</c>), and the baker's
    /// (<c>0x42e37e</c>). The rest are the four mines', the two smelters', the toolmaker's, the weaponsmith's, and the
    /// boat builder's (<c>0x42e429</c>). The first ten ask 13 bytes into the handler, except the mill's. Its handler
    /// first reads the building's bytes (<c>0x42e2a0</c> to <c>0x42e2c5</c>) and asks at <c>0x42e2d2</c>. The others
    /// ask further in (<c>docs/rules/mining-buildings.md</c>). A tool word is 0 for no tool: the second is 0 in every
    /// handler but the toolmaker's and the weaponsmith's.
    /// </summary>
    public static readonly (BuildingType Type, int Address)[] WorkerRequestAddresses =
    [
        (BuildingType.Woodcutter, 0x42d952),
        (BuildingType.Stonecutter, 0x42d994),
        (BuildingType.Forester, 0x42d9d6),
        (BuildingType.Sawmill, 0x42da18),
        (BuildingType.Fisher, 0x42e0c5),
        (BuildingType.Farm, 0x42e26b),
        (BuildingType.Butcher, 0x42e1c0),
        (BuildingType.PigFarm, 0x42e107),
        (BuildingType.Mill, 0x42e2d2),
        (BuildingType.Baker, 0x42e38b),
        (BuildingType.GraniteMine, 0x42dae8),
        (BuildingType.CoalMine, 0x42dbc6),
        (BuildingType.IronMine, 0x42dca4),
        (BuildingType.GoldMine, 0x42dd82),
        (BuildingType.IronSmelter, 0x42de60),
        (BuildingType.GoldSmelter, 0x42dfa5),
        (BuildingType.Toolmaker, 0x42e554),
        (BuildingType.Weaponsmith, 0x42e6be),
        (BuildingType.BoatBuilder, 0x42e45b),
    ];

    /// <summary>
    /// The three military types with the instruction of their handler that loads the table of the building's room (<c>lea esi, table</c>,
    /// 0x42efa9, 0x42f02d, and 0x42f0b1) and the table itself (<c>0x42efc6</c>, <c>0x42f04a</c>, and <c>0x42f0cb</c>): ten bytes, a count
    /// 0 to 4 for each of two states of a status bit (<c>docs/rules/military-buildings.md</c>).
    /// </summary>
    internal static readonly (BuildingType Type, int LoadAddress, int Table)[] KnightRoomTables =
    [
        (BuildingType.GuardHut, 0x42efa9, 0x42efc6),
        (BuildingType.Watchtower, 0x42f02d, 0x42f04a),
        (BuildingType.LargeCastle, 0x42f0b1, 0x42f0cb),
    ];

    /// <summary>
    /// The distance from the instruction that loads a room table to the <c>mov eax, imm32</c> that follows it (0x42efb7, 0x42f03b, 0x42f0bf):
    /// the immediate is the gold the building holds, 2, 4, or 8 (<c>docs/rules/military-gold.md</c>).
    /// </summary>
    internal const int GoldRoomOffset = 14;

    /// <summary>
    /// The instruction that ends the attack window's count of knights (<c>0x4448ed</c>, <c>cmp word ptr [edi+8], imm8</c>): the immediate
    /// is the number of rings counted around the target, 32 (<c>docs/rules/military-attack.md</c>).
    /// </summary>
    internal const int AttackReachAddress = 0x4448ed;

    /// <summary>
    /// The <c>mov eax, imm32</c> of the click on an enemy military building for each target type (<c>0x443e92</c>, <c>0x443ea5</c>,
    /// <c>0x443eb8</c>, and <c>0x443ec4</c>, the last the branch of every type but the three): the immediate is the most knights the window
    /// offers against the type, 3, 6, 12, and 20 (<c>docs/rules/military-attack.md</c>).
    /// </summary>
    internal static readonly (BuildingType Type, int MoveAddress)[] AttackOffers =
    [
        (BuildingType.GuardHut, 0x443e92),
        (BuildingType.Watchtower, 0x443ea5),
        (BuildingType.LargeCastle, 0x443eb8),
        (BuildingType.Castle, 0x443ec4),
    ];

    /// <summary>The index of the byte of a room table that is the building's room: the count 4 with the status bit clear.</summary>
    internal const int KnightRoomIndex = 4;

    /// <summary>The occupation steps of a room table: the first five bytes are the knights wanted at the steps 0 to 4 (<c>0x42f0d5</c>).</summary>
    internal const int OccupationSteps = 5;

    /// <summary>
    /// The territory update's weight rows (<c>docs/rules/territory.md</c>): for each claiming type the instruction of the influence scan
    /// that loads its row (<c>lea esi, row</c>, 0x45e625 for the castle and the large castle, 0x45e648 for the watchtower, and 0x45e66b
    /// for the guard hut) and the row itself, ten bytes indexed by the radius mask's value (9 less the distance from the building; the
    /// byte 0xff holds the node outright). The castle and the large castle share the row.
    /// </summary>
    internal static readonly (BuildingType Type, int LoadAddress, int Row)[] ClaimRows =
    [
        (BuildingType.Castle, 0x45e625, 0x45e881),
        (BuildingType.LargeCastle, 0x45e625, 0x45e881),
        (BuildingType.Watchtower, 0x45e648, 0x45e88b),
        (BuildingType.GuardHut, 0x45e66b, 0x45e895),
    ];

    /// <summary>The instruction that loads the radius mask (<c>lea esi, mask</c>) and the mask: 17 rows of 17 bytes around the building's node.</summary>
    internal const int ClaimMaskLoadAddress = 0x45e6cd;

    internal const int ClaimMaskAddress = 0x45e89f;

    /// <summary>The address of the builder's order of materials: a 16-bit word for each building type 0 to 0x17, a set bit meaning a stone (<c>0x43f0ba</c>).</summary>
    public const int MaterialOrderAddress = 0x43f0ba;

    /// <summary>The table of the digging byte of the mines: one byte for each of the types 5 to 8, the type of the deposit the miner digs (<c>0x43dc83</c>).</summary>
    public const int MineDepositAddress = 0x43dc83;

    /// <summary>The table of what a dig brings out: the good's number for each deposit type 0 to 4 (<c>0x434941</c>).</summary>
    public const int DepositYieldAddress = 0x434941;

    /// <summary>The first mine type (the granite mine) and the number of mine types.</summary>
    const int FirstMineCode = 5;

    const int MineTypes = 4;

    /// <summary>The address of the builder's steps: two 16-bit words for each building type, one before the progress word reaches <c>0x8000</c> and one after (<c>0x43f0fa</c>).</summary>
    public const int BlowStepAddress = 0x43f0fa;

    /// <summary>
    /// The address of the weight of each building type, one byte for each code 0 to 24 (<c>0x41e615</c>, <c>docs/rules/computer-executor.md</c>, "The weight
    /// counter"): the table at the state's word <c>+0xdc</c> that a finished building adds to a player's counter <c>+0x116</c> and a removed one takes off.
    /// </summary>
    public const int BuildingWeightAddress = 0x41e615;

    /// <summary>The bytes of the routine for one good: the rank of good g is the immediate at <see cref="TransportPriorityAddress"/> + 8 * (g - 1) + 1.</summary>
    public const int TransportPriorityStep = 8;

    /// <summary>The opcode of <c>mov al, imm8</c>, which starts each good's step of the routine.</summary>
    public const byte MovAlOpcode = 0xb0;

    /// <summary>
    /// Reads the tables from the bytes of <c>Siedler1.exe</c>. Throws <see cref="InvalidDataException"/> when the
    /// bytes are no executable or a table lies outside the data the file holds.
    /// </summary>
    public static RuleTables Import(byte[] exe) => Import(exe, JobTablesRegistry.Modules());

    /// <summary>
    /// Reads the tables as <see cref="Import(byte[])"/> does, with the job data read by <paramref name="modules"/>: the data of a job
    /// whose module is absent is unread, and reading it is an error (<see cref="RuleTables.Get{T}"/>).
    /// </summary>
    internal static RuleTables Import(byte[] exe, IReadOnlyList<IJobTables> modules)
    {
        var classes = Slice(exe, ClassTableAddress, RuleTables.ClassCount);
        // Each row of the program's table holds one byte for each good in the order of the codes; the rule tables name the good.
        var startStock = new IReadOnlyDictionary<Good, byte>[RuleTables.StartStockRows];
        for (var row = 0; row < RuleTables.StartStockRows; row++)
        {
            var counts = Slice(exe, StartStockAddress + row * GoodTables.Count, GoodTables.Count);
            startStock[row] = GoodTables.All.ToDictionary(
                good => new Good { Name = good.Name },
                good => counts[good.Code - 1]
            );
        }

        var steps = Slice(exe, StepTimeAddress + 2 * RuleTables.StepTimeFirst, 2 * RuleTables.StepTimeCount);
        var windows = Slice(exe, ScanWindowAddress, 2 * RuleTables.ScanWindowCount);

        return new RuleTables(
            [.. classes.Select(code => new ObjectClass { Value = code })],
            startStock,
            [.. Enumerable.Range(0, RuleTables.StepTimeCount).Select(i => BitConverter.ToUInt16(steps, 2 * i))],
            [.. Enumerable.Range(0, RuleTables.ScanWindowCount).Select(i => BitConverter.ToUInt16(windows, 2 * i))],
            Words(Slice(exe, FigureBaseAddress, 4 * RuleTables.FigureBaseRowCount)),
            Words(Slice(exe, FigureOffsetAddress, 1024)),
            Slice(exe, WalkRowAddress, RuleTables.WalkRowCount * RuleTables.WalkRowSize),
            Words(Slice(exe, CarriedFigureAddress, 2 * RuleTables.CarriedFigureCount)),
            Slice(exe, RoadCapacityAddress, RuleTables.RoadCapacityCount),
            [.. Slice(exe, FrameRowAddress, RuleTables.FrameRowCount).Select(row => (sbyte)row)],
            Words(Slice(exe, IdlePhaseAddress, 2 * RuleTables.IdlePhaseCount)),
            Words(Slice(exe, IdleFigureAddress, 2 * RuleTables.IdleFigureCount)),
            [.. Slice(exe, IdleOffsetAddress, RuleTables.IdleOffsetCount).Select(offset => (sbyte)offset)],
            [.. DistributionAddresses.Select(address => DistributionOrder(exe, address))],
            DistributionDefaults(exe),
            MilitaryDefaults(exe),
            JobData(exe, modules),
            Catalog(exe),
            // The door of a place with no building is the first byte of the door table, which no type's entry holds.
            DoorSpeedBytes(exe)[0],
            EnemyScanTable(exe),
            FightBlowsTable(exe),
            CharacterWords(exe),
            RoadAvoidanceShapes(exe),
            ObjectCounters(exe),
            AttackChances(exe)
        );
    }

    /// <summary>The place where the attack task loads the address of its table of chances (<c>0x46c2b6</c>, <c>lea esi, [0x46c240]</c>).</summary>
    internal const int AttackChanceLoadAddress = 0x46c2b6;

    /// <summary>The attack task's table of chance factors, one word for each military level (<c>0x46c240</c>, <c>docs/rules/computer-attack.md</c>).</summary>
    internal const int AttackChanceAddress = 0x46c240;

    // The task loads the table's address (0x46c2b6) and the table holds one word for each of the 17 military levels. A routine that loads
    // another address refuses the program.
    internal static AttackChanceTable AttackChances(byte[] exe)
    {
        Expect(
            exe,
            AttackChanceLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(AttackChanceAddress)],
            "loads the attack task's table of chances"
        );

        return new AttackChanceTable([
            .. Words(Slice(exe, AttackChanceAddress, 2 * AttackChanceTable.Count))
                .Select(word => unchecked((ushort)word)),
        ]);
    }

    /// <summary>The farm's avoidance shape of the computer player's road search: 7 rows of 7 costs (<c>0x46f6f1</c>, <c>docs/rules/computer-roads.md</c>).</summary>
    internal const int FarmAvoidanceAddress = 0x46f6f1;

    /// <summary>The forester's avoidance shape: 13 rows of 13 costs, which follow the farm's shape directly (<c>0x46f722</c>).</summary>
    internal const int ForesterAvoidanceAddress = 0x46f722;

    // The search (0x46e00b) points at the two shapes as data between the routines of the computer player's roads. A shape that holds a cost
    // above 63 (the cap of a grid cell) refuses the program.
    internal static RoadAvoidance RoadAvoidanceShapes(byte[] exe)
    {
        var farm = Slice(exe, FarmAvoidanceAddress, RoadAvoidance.FarmSide * RoadAvoidance.FarmSide);
        var forester = Slice(exe, ForesterAvoidanceAddress, RoadAvoidance.ForesterSide * RoadAvoidance.ForesterSide);
        if (farm.Concat(forester).Any(cost => cost > 0x3f))
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no road search as expected: the avoidance shapes at 0x{FarmAvoidanceAddress:x} hold a cost above 63."
            );
        }

        return new RoadAvoidance(farm, forester);
    }

    /// <summary>The blow sequences of a fight: eight rows of 16 bytes, an entry with the top bit set ends a row (<c>0x4321ff</c> reads them, <c>docs/rules/military-fight.md</c>).</summary>
    internal const int FightSequenceAddress = 0x43217f;

    /// <summary>The number of poses each blow value draws from: one byte for each of the values 0 to 4.</summary>
    internal const int FightChoiceAddress = 0x432745;

    /// <summary>The poses of the blows: a row of 16 bytes for each blow value, a nibble for each of the two knights' frame offsets.</summary>
    internal const int FightPoseAddress = 0x43274a;

    // The tables of the blows (0x4321ff): the program holds them as data between the routines of the fight states. A table of another
    // shape refuses the program.
    internal static Domain.Military.FightBlows FightBlowsTable(byte[] exe)
    {
        try
        {
            return new Domain.Military.FightBlows(
                Slice(
                    exe,
                    FightSequenceAddress,
                    Domain.Military.FightBlows.Sequences * Domain.Military.FightBlows.RowSize
                ),
                Slice(exe, FightChoiceAddress, Domain.Military.FightBlows.Values),
                Slice(exe, FightPoseAddress, Domain.Military.FightBlows.Values * Domain.Military.FightBlows.RowSize)
            );
        }
        catch (ArgumentException problem)
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no figure routine as expected: the blow tables of a fight at 0x{FightSequenceAddress:x} are malformed ({problem.Message})."
            );
        }
    }

    /// <summary>The door speed table as the program holds it: one byte for each building type and for each type with the constructing bit (<see cref="DoorSpeedAddress"/>).</summary>
    internal static byte[] DoorSpeedBytes(byte[] exe) => Slice(exe, DoorSpeedAddress, BuildingTables.DoorSlots);

    /// <summary>The size table as the program holds it: one byte for each building type 0 to 0x17 (<see cref="BuildingSizeAddress"/>).</summary>
    internal static byte[] BuildingSizeBytes(byte[] exe) => Slice(exe, BuildingSizeAddress, BuildingTables.TableTypes);

    /// <summary>The needs table as the program holds it: the planks and the stones of each building type 0 to 0x17 (<see cref="BuildingNeedsAddress"/>).</summary>
    internal static byte[] BuildingNeedsBytes(byte[] exe) =>
        Slice(exe, BuildingNeedsAddress, 2 * BuildingTables.TableTypes);

    /// <summary>The number of goods the good class table and the good kind table cover (good numbers are 5 bits).</summary>
    internal const int GoodSlots = 32;

    /// <summary>The good kind table as the program holds it: one byte for each of the 32 good numbers (<see cref="GoodKindAddress"/>).</summary>
    internal static byte[] GoodKindBytes(byte[] exe) => Slice(exe, GoodKindAddress, GoodSlots);

    /// <summary>The good class table as the program holds it, decoded: the request of each of the 32 good numbers, null for storage at once.</summary>
    internal static GoodClass?[] GoodClassTable(byte[] exe) => GoodClasses(Slice(exe, GoodClassAddress, 2 * GoodSlots));

    /// <summary>
    /// The jobs of the catalog: each job of the engine that has a stable name, with the name and evidence its type declares and its number
    /// as the original's code. The jobs of the original that the engine does not port are no entries.
    /// </summary>
    internal static ImmutableArray<JobEntry> JobEntries { get; } =
    [
        .. Job.Ported.Select(job => new JobEntry
        {
            Name = job.Name,
            NameEvidence = job.NameEvidence,
            OriginalCode = job.OriginalCode,
        }),
    ];

    // The catalog of the original's 26 goods, 24 building types, and ported jobs. A good has its code, its name and evidence (GoodTables), its request
    // from the class table, its counter from the kind table, its rank from the routine of the transport priorities, the two rules the
    // program holds as comparisons of the good's code (the handover's counter, resource 1), and its push-out residue, the low three
    // bits of the code (0x46505a writes the code itself; no table holds the value). A building type has its code, name, and
    // evidence (BuildingTables) and the facts of its tables (Buildings).
    internal static ContentCatalog Catalog(byte[] exe)
    {
        var classes = GoodClassTable(exe);
        var kinds = GoodKindBytes(exe);
        var ranks = TransportPriorityRanks(exe);
        var evacuation = TransportPriorityRanks(exe, GoodsOrderAddress, "goods order");
        var buildings = Buildings(exe);
        try
        {
            return new ContentCatalog(
                GoodTables.All.Select(good => new GoodEntry
                {
                    Name = good.Name,
                    NameEvidence = good.Evidence,
                    OriginalCode = good.Code,
                    Request = classes[good.Code],
                    Counter = kinds[good.Code] switch
                    {
                        0 => FillCounter.Low,
                        1 => FillCounter.High,
                        _ => FillCounter.None,
                    },
                    HandoverCounter = GoodTables.HandoverCounter(good.Code),
                    CountsAgainstResource1 = GoodTables.CountsAgainstResource1(good.Code),
                    TransportRank = ranks[good.Code - 1],
                    EvacuationRank = evacuation[good.Code - 1],
                    PushOutResidue = good.Code & 7,
                }),
                buildings,
                JobEntries
            );
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no goods, building types, and jobs as expected: {e.Message}",
                e
            );
        }
    }

    // The 24 building types with the facts of the program's tables: the size (0x42d307), the needs (0x449f18), the two door speeds
    // (0x43c92b), the worker (the handlers, 0x42cd1d), the order of materials (0x43f0ba), and the two blow steps (0x43f0fa). The castle is
    // in none of the size, needs, order, and blow tables (they hold the types 0 to 0x17): it has no size, no needs, no worker, no
    // materials, and no blows.
    static List<BuildingEntry> Buildings(byte[] exe)
    {
        var doors = DoorSpeedBytes(exe);
        var sizes = BuildingSizeBytes(exe);
        var needs = BuildingNeedsBytes(exe);
        var orders = Words(Slice(exe, MaterialOrderAddress, 2 * BuildingTables.TableTypes));
        var blows = Words(Slice(exe, BlowStepAddress, 4 * BuildingTables.TableTypes));
        var weights = Slice(exe, BuildingWeightAddress, BuildingTables.TableTypes + 1);
        var workers = WorkerRequestAddresses.ToDictionary(
            request => BuildingTables.CodeOf(request.Type),
            request => WorkerRequest(exe, request.Address)
        );

        var rooms = KnightRoomTables.ToDictionary(
            room => BuildingTables.CodeOf(room.Type),
            room =>
            {
                Expect(
                    exe,
                    room.LoadAddress,
                    [0x8d, 0x35, .. BitConverter.GetBytes(room.Table)],
                    "loads the room table"
                );

                var goldAt = room.LoadAddress + GoldRoomOffset;
                Expect(exe, goldAt, [0xb8], "moves the gold room into a register");

                return (
                    Gold: BitConverter.ToInt32(Slice(exe, goldAt + 1, 4)),
                    Room: (int)Slice(exe, room.Table + KnightRoomIndex, 1)[0],
                    Table: Slice(exe, room.Table, OccupationSteps).Select(step => (int)step).ToImmutableArray()
                );
            }
        );

        Expect(exe, AttackReachAddress, [0x66, 0x83, 0x7f, 0x08], "ends the count at a ring limit");
        var reach = (int)Slice(exe, AttackReachAddress + 4, 1)[0];
        var offers = AttackOffers.ToDictionary(
            offer => BuildingTables.CodeOf(offer.Type),
            offer =>
            {
                Expect(exe, offer.MoveAddress, [0xb8], "moves the most knights the window offers into a register");

                return new AttackRule
                {
                    Reach = reach,
                    Offer = BitConverter.ToInt32(Slice(exe, offer.MoveAddress + 1, 4)),
                };
            }
        );

        var claims = ClaimTables(exe);
        var diggingBytes = Slice(exe, MineDepositAddress, MineTypes);
        var yieldBytes = Slice(exe, DepositYieldAddress, MineTypes + 1);

        return
        [
            .. BuildingTables.All.Select(type =>
            {
                var tabled = BuildingTables.HasTableEntry(type.Code);

                return new BuildingEntry
                {
                    Name = type.Name,
                    NameEvidence = type.Evidence,
                    OriginalCode = type.Code,
                    // Two commands of one tick that differ only in the type come in the order of the original's codes.
                    TieRank = type.Code,
                    Size =
                        tabled && sizes[type.Code] is 0 or 1 or 2 ? (BuildingSize)sizes[type.Code] : BuildingSize.None,
                    Needs = tabled
                        ? new BuildingNeeds { Planks = needs[2 * type.Code], Stones = needs[2 * type.Code + 1] }
                        : new BuildingNeeds { Planks = 0, Stones = 0 },
                    StandingDoor = doors[type.Code],
                    ConstructingDoor = doors[type.Code | BuildingTables.ConstructingBit],
                    Worker = workers.GetValueOrDefault(type.Code),
                    Digs = type.Code is >= FirstMineCode and < FirstMineCode + MineTypes
                        ? new MineDigging
                        {
                            Deposit = diggingBytes[type.Code - FirstMineCode],
                            Yields = GoodTables.GoodOf(
                                yieldBytes[diggingBytes[type.Code - FirstMineCode]],
                                $"the dig of the mine of the type {type.Code}"
                            ),
                        }
                        : null,
                    Stones = tabled
                        ? [.. Enumerable.Range(0, 16).Select(turn => (((ushort)orders[type.Code] >> turn) & 1) != 0)]
                        : [],
                    EarlyBlowStep = tabled ? (ushort)blows[2 * type.Code] : (ushort)0,
                    LateBlowStep = tabled ? (ushort)blows[2 * type.Code + 1] : (ushort)0,
                    SecondFigure = BuildingTables.TakesSecondFigure(type.Code),
                    IsStorage = BuildingTables.IsStorage(type.Code),
                    KnightRoom = rooms.GetValueOrDefault(type.Code).Room,
                    GoldRoom = rooms.GetValueOrDefault(type.Code).Gold,
                    Weight = type.Code < weights.Length ? weights[type.Code] : 0,
                    Attack = offers.GetValueOrDefault(type.Code),
                    OccupationRoom = rooms.TryGetValue(type.Code, out var room) ? room.Table : [],
                    Claim = claims.GetValueOrDefault(type.Code),
                };
            }),
        ];
    }

    // What each job owns, read by its tables module (JobTablesRegistry, written by the generator from the modules). The draw routine
    // must load the figure tables the adds are read for, else the program is not the one the rules were read from and the figures
    // would be wrong.
    static List<(Job Job, object Data)> JobData(byte[] exe, IReadOnlyList<IJobTables> modules)
    {
        Expect(
            exe,
            FigureBaseLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(FigureBaseAddress)],
            "loads the figure bases"
        );
        Expect(
            exe,
            FigureOffsetLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(FigureOffsetAddress)],
            "loads the figure offsets"
        );
        var data = new List<(Job Job, object Data)>();
        foreach (var module in modules)
        {
            module.Read(exe, data);
        }

        // A job's data that no module read is no default: each job type declares the data it owns (Job.Data), and the install is
        // refused where a module left one unread.
        foreach (var job in Enumerable.Range(0, JobNumbers).Select(Job.Of))
        {
            foreach (var type in job.Data)
            {
                if (!data.Any(entry => entry.Job.Equals(job) && entry.Data.GetType() == type))
                {
                    throw new InvalidDataException(
                        $"Siedler1.exe holds no job data as expected: no tables module read the {type.Name} of the job {job.GetType().Name}."
                    );
                }
            }
        }

        return data;
    }

    /// <summary>
    /// Expects the stub of <paramref name="job"/> in the table of the figure handlers (<see cref="JobStubAddress"/>) to jump to
    /// <paramref name="handler"/>, else the program is not the one the job's adds were read from.
    /// </summary>
    internal static void ExpectStub(byte[] exe, Job job, int handler, string what)
    {
        var stub = JobStubAddress + JobStubSize * job.OriginalCode!.Value;
        Expect(exe, stub, [0xe9, .. BitConverter.GetBytes(handler - (stub + 5))], what);
    }

    // A request for a worker: mov eax, job; mov [edi], eax; mov eax, tool; mov [edi+0x18], eax; mov eax, tool2; mov [edi+0x1c], eax. The
    // tool words halved are the goods; the second is 0 in every handler but the toolmaker's and the weaponsmith's. A job with no entry among
    // the catalog's jobs (JobEntries), and a tool with no entry among the goods, refuse the program.
    internal static WorkerRequest WorkerRequest(byte[] exe, int address)
    {
        var code = Slice(exe, address, 23);
        if (
            code[0] != 0xb8
            || !code[5..7].SequenceEqual<byte>([0x89, 0x07])
            || code[7] != 0xb8
            || !code[12..15].SequenceEqual<byte>([0x89, 0x47, 0x18])
            || code[15] != 0xb8
            || !code[20..23].SequenceEqual<byte>([0x89, 0x47, 0x1c])
        )
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no request for a worker at 0x{address:x}: the code does not load a job and two tools as the handlers do."
            );
        }

        int number = code[1];
        if (!JobEntries.Any(job => job.OriginalCode == number))
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no request for a worker at 0x{address:x}: the job {number} has no entry among the jobs."
            );
        }

        return new WorkerRequest
        {
            Job = Job.Of(number),
            Tool = ToolGood(BitConverter.ToInt32(code, 8), address),
            SecondTool = ToolGood(BitConverter.ToInt32(code, 16), address),
        };
    }

    // The good a tool word names: twice the good's number, 0 for no tool. A tool with no entry in the goods refuses the program.
    static Good ToolGood(int tool, int address) =>
        tool == 0 ? Good.None : GoodTables.GoodOf(tool / 2, $"the tool of the request at 0x{address:x}");

    // The request word a flag item offset names: 0x42 is the first word, 0x44 the second (the class table's second byte takes the
    // second for 0x44 and the first for any other offset, as the flag pass does).
    static RequestWord WordAt(int offset) => offset == 0x44 ? RequestWord.Second : RequestWord.First;

    // The good class table: for each good a class byte and a request word offset. A class byte with its high bit set sends the good
    // to storage at once, which is no class.
    static GoodClass?[] GoodClasses(byte[] table) =>
        [
            .. Enumerable
                .Range(0, GoodSlots)
                .Select(good =>
                    (sbyte)table[2 * good] < 0
                        ? (GoodClass?)null
                        : new GoodClass { Class = table[2 * good], Word = WordAt(table[2 * good + 1]) }
                ),
        ];

    // One order of the storage's hand-out: the steps up to the word that is negative. The request word's offset must be the first or
    // the second word's (0x42 or 0x44), else the table is not where it is expected. The third word of a step is the offset of the
    // stock word from the first one (the good is the offset halved, plus 1), or -1 for the step of the food goods 1, 3, and 6.
    static DistributionStep[] DistributionOrder(byte[] exe, int address)
    {
        var steps = new List<DistributionStep>();
        while (true)
        {
            var words = Words(Slice(exe, address + 6 * steps.Count, 6));
            if (words[0] < 0)
            {
                break;
            }

            if (steps.Count >= 2 * GoodTables.Count || words[0] is not (0x42 or 0x44))
            {
                throw new InvalidDataException(
                    $"Siedler1.exe holds no order of the storage's hand-out at 0x{address:x}: step {steps.Count} is no step."
                );
            }

            steps.Add(
                new DistributionStep
                {
                    Class = new GoodClass { Class = words[1], Word = WordAt(words[0]) },
                    Goods =
                        words[2] < 0
                            ? [StepGood(1, address), StepGood(3, address), StepGood(6, address)]
                            : [StepGood(words[2] / 2 + 1, address)],
                }
            );
        }

        return [.. steps];
    }

    // The good a distribution step hands out. A code with no entry in the goods refuses the program.
    static Good StepGood(int code, int address) =>
        GoodTables.GoodOf(code, $"a step of the storage's hand-out at 0x{address:x}");

    /// <summary>
    /// The routines of the player setup that write the distribution settings' words (<c>0x42055e</c> calls them): the address, the number of
    /// words each stores, and whether the store names its offset in four bytes (the words at <c>+0x140</c> and up) or in one (the tool
    /// weights, below the player pointer) (<c>docs/rules/distribution.md</c>).
    /// </summary>
    internal static readonly (int Address, int Words, bool WideOffset)[] DistributionRoutines =
    [
        (0x445716, 4, true),
        (0x445752, 5, true),
        (0x44579c, 5, true),
        (0x4457e6, 9, false),
    ];

    // The words of the player setup (0x445716, 0x445752, 0x44579c, 0x4457e6): each is mov ax, imm16; mov ebx, [edi+0x30]; mov [ebx+disp], ax,
    // 14 bytes with a four-byte displacement and 11 with a one-byte one. The setting the displacement names starts at the immediate.
    internal static IReadOnlyDictionary<DistributionSetting, ushort> DistributionDefaults(byte[] exe)
    {
        var defaults = new Dictionary<DistributionSetting, ushort>();
        foreach (var (address, words, wide) in DistributionRoutines)
        {
            for (var word = 0; word < words; word++)
            {
                var at = address + (wide ? 14 : 11) * word;
                Expect(exe, at, [0x66, 0xb8], "loads the word of the player's default");
                Expect(
                    exe,
                    at + 4,
                    wide ? [0x8b, 0x5f, 0x30, 0x66, 0x89, 0x83] : [0x8b, 0x5f, 0x30, 0x66, 0x89, 0x43],
                    "stores the word in the player block"
                );
                var offset = wide ? BitConverter.ToInt32(Slice(exe, at + 10, 4)) : (sbyte)Slice(exe, at + 10, 1)[0];
                var setting =
                    DistributionSetting.AtOffset(offset)
                    ?? throw new InvalidDataException(
                        $"the player setup at 0x{at:x} stores at {offset}, which is no distribution setting"
                    );
                defaults[setting] = BitConverter.ToUInt16(Slice(exe, at + 2, 2));
            }
        }

        return defaults;
    }

    /// <summary>The routine the player setup calls for a character from 1 to 11 (<c>0x420ba0</c>, <c>docs/rules/computer-player.md</c>).</summary>
    internal const int CharacterRoutineAddress = 0x420ba0;

    /// <summary>The first of the six tables of eleven words the character routine reads, one word for each character (<c>0x420c41</c>); the next table follows after 22 bytes.</summary>
    internal const int CharacterTablesAddress = 0x420c41;

    // The routine (0x420ba0) turns the character into the byte index of its word, 2 * (character - 1), and then six times loads a table's
    // address, reads the word at that index, and stores it at +0x18e, +0x190, +0x192, +0x194, +0x196, and +0x198 of the player block. A routine of
    // another shape, or a table the six stores do not name in order, refuses the program.
    internal static CharacterTable CharacterWords(byte[] exe)
    {
        Expect(
            exe,
            CharacterRoutineAddress,
            [0x66, 0x83, 0x6f, 0x08, 0x01, 0x66, 0x8b, 0x47, 0x08, 0x66, 0x01, 0x47, 0x08],
            "turns the character into the index of its word"
        );
        var rows = Enumerable.Range(0, Character.Last).Select(_ => new ushort[CharacterTable.Words]).ToArray();
        for (var table = 0; table < CharacterTable.Words; table++)
        {
            var at = CharacterRoutineAddress + 13 + (24 * table);
            Expect(exe, at, [0x8d, 0x35], "loads the address of a character table");
            Expect(
                exe,
                at + 6,
                [0x0f, 0xbf, 0x5f, 0x08, 0x66, 0x8b, 0x04, 0x33, 0x8b, 0x5f, 0x30, 0x66, 0x89, 0x83],
                "copies the character's word into the player block"
            );
            var source = BitConverter.ToInt32(Slice(exe, at + 2, 4));
            var store = BitConverter.ToInt32(Slice(exe, at + 20, 4));
            if (source != CharacterTablesAddress + (22 * table) || store != 0x18e + (2 * table))
            {
                throw new InvalidDataException(
                    $"Siedler1.exe holds no figure routine as expected: the character routine at 0x{at:x} copies from 0x{source:x} to +0x{store:x}."
                );
            }

            var words = Words(Slice(exe, source, 2 * Character.Last));
            for (var character = 0; character < Character.Last; character++)
            {
                rows[character][table] = (ushort)words[character];
            }
        }

        return new CharacterTable(rows);
    }

    /// <summary>The place where <c>Ai_RunSearches</c> loads the address of its object counter table (<c>0x479053</c>, <c>lea esi, [0x479213]</c>).</summary>
    internal const int ObjectCounterLoadAddress = 0x479053;

    /// <summary>The object counter table of the computer opponent's ring searches (<c>0x479213</c>, <c>docs/rules/computer-survey.md</c>).</summary>
    internal const int ObjectCounterAddress = 0x479213;

    // The search routine loads the table's address (0x479053) and the table holds one byte for each of the 128 object codes. A routine that
    // loads another address refuses the program.
    internal static ObjectCounterTable ObjectCounters(byte[] exe)
    {
        Expect(
            exe,
            ObjectCounterLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(ObjectCounterAddress)],
            "loads the object counter table of the ring searches"
        );

        return new ObjectCounterTable(Slice(exe, ObjectCounterAddress, ObjectCounterTable.Count));
    }

    /// <summary>The first of the four byte stores of the occupation settings in the player setup (<c>0x42055e</c>): <c>mov al, imm8; mov ebx, [edi+0x30]; mov [ebx-4+line], al</c>, 8 bytes each.</summary>
    internal const int OccupationStoreAddress = 0x4207a5;

    /// <summary>The word store of the castle's wanted defenders in the player setup: <c>mov ax, imm16; mov ebx, [edi+0x30]; mov [ebx+0x18a], ax</c>.</summary>
    internal const int DefendersStoreAddress = 0x42082f;

    // The military settings a player starts with (0x42055e, docs/rules/military-settings.md): each line's byte holds the ideal occupation in its
    // high nibble and the kept minimum in its low nibble, and the castle wants the stored count of defenders. The setup stores no
    // choice of attackers: it clears the player byte 2, so the attackers start weak (0).
    internal static IReadOnlyDictionary<MilitarySetting, int> MilitaryDefaults(byte[] exe)
    {
        var defaults = new Dictionary<MilitarySetting, int> { [MilitarySetting.Attackers] = 0 };
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            var at = OccupationStoreAddress + 8 * line;
            Expect(exe, at, [0xb0], "loads the occupation byte of the player's default");
            Expect(
                exe,
                at + 2,
                [0x8b, 0x5f, 0x30, 0x88, 0x43, (byte)(0xfc + line)],
                "stores the byte before the player block"
            );
            var value = Slice(exe, at + 1, 1)[0];
            // The occupation indexes the five-entry room table, and the panels never leave a kept minimum above its occupation.
            if (value >> 4 > MilitarySetting.MaxStep || (value & 0xf) > value >> 4)
            {
                throw new InvalidDataException(
                    $"Siedler1.exe holds no figure routine as expected: the player setup stores 0x{value:x2} for the line {line}, which is no occupation of 0 to {MilitarySetting.MaxStep} with a kept minimum at most as high."
                );
            }

            defaults[MilitarySetting.Occupation(line)] = value >> 4;
            defaults[MilitarySetting.Kept(line)] = value & 0xf;
        }

        Expect(exe, DefendersStoreAddress, [0x66, 0xb8], "loads the castle's defenders");
        Expect(
            exe,
            DefendersStoreAddress + 4,
            [0x8b, 0x5f, 0x30, 0x66, 0x89, 0x83, 0x8a, 0x01, 0x00, 0x00],
            "stores the defenders in the player block"
        );
        defaults[MilitarySetting.CastleDefenders] = BitConverter.ToUInt16(Slice(exe, DefendersStoreAddress + 2, 2));

        return defaults;
    }

    /// <summary>The words of the scan of the enemy distance (<c>0x45f402</c>): the byte offsets of the spiral's node offsets, three groups, each closed by the word -1.</summary>
    internal const int EnemyScanAddress = 0x45f565;

    /// <summary>The first group's seed of the spiral table, a pair of signed bytes: the table builder (<c>0x41e726</c>) takes 49 seeds, 12 bytes apart, after the first entry's two bytes.</summary>
    internal const int SpiralSeedAddress = 0x6745d8;

    const int SpiralSeedCount = 49;
    const int SpiralSeedStride = 12;
    const int EnemyScanWords = 93;

    // The groups the scan of the enemy distance reads (0x45f402, docs/rules/military-buildings.md, "The enemy distance"): the words at 0x45f565 are
    // four times an entry of the spiral table that 0x41f6a5 turns into node offsets, the entries 0 to 294. The builder 0x41e726 makes entry 0 the
    // node itself and each of the 49 groups of six the six rotations of its seed (the engine's Spiral rule, which the seeds of the first 43
    // groups follow; the seeds after them are the program's own and lie far out). A word below 0 closes a group. A table of another shape
    // refuses the program.
    internal static Domain.Military.EnemyScan EnemyScanTable(byte[] exe)
    {
        var words = Words(Slice(exe, EnemyScanAddress, 2 * EnemyScanWords));
        var entries = new List<(int Dx, int Dy)> { (0, 0) };
        var seeds = Slice(exe, SpiralSeedAddress, (SpiralSeedStride * (SpiralSeedCount - 1)) + 2);
        for (var group = 0; group < SpiralSeedCount; group++)
        {
            int x = (sbyte)seeds[SpiralSeedStride * group];
            int y = (sbyte)seeds[(SpiralSeedStride * group) + 1];
            for (var turn = 0; turn < 6; turn++)
            {
                entries.Add((x, y));
                (x, y) = (x - y, x);
            }
        }

        var groups = new List<List<(int Dx, int Dy)>> { new() };
        foreach (var word in words)
        {
            if (word >= 0 && (word % 4 != 0 || word / 4 >= entries.Count))
            {
                throw new InvalidDataException(
                    $"Siedler1.exe holds no figure routine as expected: the scan of the enemy distance at 0x{EnemyScanAddress:x} names no entry of the spiral table."
                );
            }

            if (word >= 0)
            {
                groups[^1].Add(entries[word / 4]);
            }
            else if (groups[^1].Count == 0)
            {
                break;
            }
            else
            {
                groups.Add([]);
            }

            if (groups.Count > Domain.Military.EnemyScan.Groups)
            {
                break;
            }
        }

        // The word that closes the third group leaves a fourth, empty group behind.
        if (
            groups.Count != Domain.Military.EnemyScan.Groups + 1
            || groups.Take(Domain.Military.EnemyScan.Groups).Any(g => g.Count == 0)
        )
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no figure routine as expected: the scan of the enemy distance at 0x{EnemyScanAddress:x} holds no three groups."
            );
        }

        return new Domain.Military.EnemyScan(groups.Take(Domain.Military.EnemyScan.Groups));
    }

    // The words of the pig growth table (0x433684), where the pig farmer's work ends at the address.
    internal static ImmutableArray<ushort> PigGrowth(byte[] exe)
    {
        var bytes = Slice(exe, PigGrowthAddress, 2 * PigGrowthCount);

        return [.. Enumerable.Range(0, PigGrowthCount).Select(i => BitConverter.ToUInt16(bytes, 2 * i))];
    }

    internal static ushort Immediate(byte[] exe, int address)
    {
        Expect(exe, address, AddFigureWord, "adds to the figure word");

        return BitConverter.ToUInt16(Slice(exe, address + AddFigureWord.Length, 2));
    }

    // The claim of each claiming type, read from its weight row. The radius mask must be the one the engine's distance makes (9 less the
    // distance out to 8, 0 beyond): else the program is not the one the rules were read from.
    static Dictionary<int, TerritoryClaim> ClaimTables(byte[] exe)
    {
        Expect(
            exe,
            ClaimMaskLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(ClaimMaskAddress)],
            "loads the radius mask"
        );
        var side = 2 * TerritoryClaim.MostRadius + 1;
        var mask = Slice(exe, ClaimMaskAddress, side * side);
        for (var row = 0; row < side; row++)
        {
            for (var column = 0; column < side; column++)
            {
                var distance = TerritoryClaim.Distance(
                    column - TerritoryClaim.MostRadius,
                    row - TerritoryClaim.MostRadius
                );
                var expected = Math.Max(0, TerritoryClaim.MostRadius + 1 - distance);
                if (mask[row * side + column] != expected)
                {
                    throw new InvalidDataException(
                        $"Siedler1.exe holds no radius mask as expected: the byte at column {column}, row {row} of the mask at 0x{ClaimMaskAddress:x} is not {expected}."
                    );
                }
            }
        }

        var claims = new Dictionary<int, TerritoryClaim>();
        foreach (var (type, load, row) in ClaimRows)
        {
            Expect(exe, load, [0x8d, 0x35, .. BitConverter.GetBytes(row)], "loads the weight row");
            var bytes = Slice(exe, row, TerritoryClaim.MostRadius + 2);
            claims[BuildingTables.CodeOf(type)] = new TerritoryClaim
            {
                Weights =
                [
                    .. Enumerable
                        .Range(0, TerritoryClaim.MostRadius + 1)
                        .Select(distance => bytes[TerritoryClaim.MostRadius + 1 - distance])
                        .Select(weight => weight >= 0x80 ? TerritoryClaim.Full : (int)weight),
                ],
            };
        }

        return claims;
    }

    internal static void Expect(byte[] exe, int address, byte[] code, string what)
    {
        if (!Slice(exe, address, code.Length).SequenceEqual(code))
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no figure routine as expected: the code at 0x{address:x} no longer {what}."
            );
        }
    }

    // The rank of each good from the routine's instructions. Each good's step must start with mov al, imm8, and the ranks
    // must be 1 to 26 each once: else the routine is not where the table is expected, and the game would run with wrong
    // priorities.
    static byte[] TransportPriorityRanks(
        byte[] exe,
        int address = TransportPriorityAddress,
        string table = "transport priority"
    )
    {
        var goods = GoodTables.Count;
        var code = Slice(exe, address, TransportPriorityStep * goods);
        var ranks = new byte[goods];
        for (var good = 0; good < goods; good++)
        {
            if (code[TransportPriorityStep * good] != MovAlOpcode)
            {
                throw new InvalidDataException(
                    $"Siedler1.exe holds no {table} table at 0x{address:x}: no mov al for good {good + 1}."
                );
            }

            ranks[good] = code[TransportPriorityStep * good + 1];
        }

        if (!ranks.Order().SequenceEqual(Enumerable.Range(1, goods).Select(rank => (byte)rank)))
        {
            throw new InvalidDataException(
                $"Siedler1.exe holds no {table} table at 0x{address:x}: the ranks are not 1 to {goods} each once."
            );
        }

        return ranks;
    }

    static short[] Words(byte[] bytes) =>
        [.. Enumerable.Range(0, bytes.Length / 2).Select(i => BitConverter.ToInt16(bytes, 2 * i))];

    // The bytes at a program address, found through the section that holds it (PE32: e_lfanew at 0x3c, the file
    // header 4 bytes after it, the image base at +28 of the optional header, 40 bytes for each section header).
    internal static byte[] Slice(byte[] exe, int address, int count)
    {
        try
        {
            var pe = BitConverter.ToInt32(exe, 0x3c);
            if (exe[0] != 'M' || exe[1] != 'Z' || BitConverter.ToInt32(exe, pe) != 0x4550)
            {
                throw new InvalidDataException("Siedler1.exe is no PE executable.");
            }

            var sections = BitConverter.ToUInt16(exe, pe + 6);
            var optional = pe + 24;
            var imageBase = BitConverter.ToInt32(exe, optional + 28);
            var rva = address - imageBase;
            for (var i = 0; i < sections; i++)
            {
                var header = optional + BitConverter.ToUInt16(exe, pe + 20) + 40 * i;
                var start = BitConverter.ToInt32(exe, header + 12);
                var rawSize = BitConverter.ToInt32(exe, header + 16);
                if (rva >= start && rva + count <= start + rawSize)
                {
                    return exe[(BitConverter.ToInt32(exe, header + 20) + rva - start)..][..count];
                }
            }
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException)
        {
            throw new InvalidDataException("Siedler1.exe is truncated.", e);
        }

        throw new InvalidDataException($"Siedler1.exe holds no data at 0x{address:x}.");
    }
}
