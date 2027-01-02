// Emulates the map-start code of Siedler1.exe and prints the values it produces. It is the emulator harness
// of ADR 0008: it reads the program from the Ghidra project it runs in and commits no program bytes. Run it
// through emulate.py (see README.md), which imports Siedler1.exe from the install.
//
// The game code keeps its registers in a block that EDI points to, and the game state at the block's +0x34
// pointer. The script builds both in unused memory, loads the input, runs the original's instructions from
// a start address to a stop address, and reads the result back. Each script argument is one command, with
// hexadecimal words and no spaces. A launch is one emulate.py call. Its commands are independent: each prints the
// lines it prints in a launch of its own (INV-0018). A command that fails ends a launch that runs no draw: batch, and
// emulate.py prints nothing on stdout for the call. A command of a draw: batch that fails prints a failure line, and
// the batch runs on.
//
//   rng:S0,S1,S2             one Rng_Step (0x466ade) from the state words S0,S1,S2; prints the new words
//   steps:N:S0,S1,S2         N steps in a row; prints the words after each
//   parse:CCCCCCCCCCCCCCCC   the seed parse (0x467e12 to 0x467f39) of 16 typed characters; prints the three
//                            seed words, or REFUSED where the code takes the error exit (0x467f49)
//   show:W0,W1,W2            the four 12-bit groups and their four characters each (0x467831 to 0x467941)
//   mask:W0,W1,W2            the map seed words the mask code (0x468b3d) stores from the seed words
//   gen:N:S0,S1,S2           MapGen_Generate (0x4216e9) for the size value N (the value Game_SetStartParams hands
//                            on) and the map seed words S0,S1,S2, from the size loop of StartScreen_StartGame
//                            (0x4685cf) through Map_SetGeometry (0x42195c) and the first two stores of
//                            MapGen_InitParams (0x421530), the spiral table builder (0x41e726) and the object
//                            size table pointer, to the end of MapGen_CountResource1 (0x421841). Prints the
//                            geometry, then after the seeding the generator words, and after each pass the
//                            generator words and one FNV-1a 64-bit digest per layer of the canonical map form
//                            (docs/rules/map-form.md); after MapGen_CountResource1 also the total
//   tables:x                 the digest of the first 256 spiral table entries, the seeds of its groups of six,
//                            and the object codes whose size byte is above 1, then the size byte of every code as runs
//   site:N:S0,S1,S2          the build-site evaluator (0x44b6e6, docs/rules/build-sites.md) on every tile of the
//                            map gen:N:S0,S1,S2 makes, for a player without a castle: a digest of the results,
//                            the count of each (node state, site) pair, and the first castle sites with their height
//   castle:N:S0,S1,S2:L:x,y;x,y;...[:sites]
//                            the castle placement (0x442704, docs/rules/castle.md) on that map at each tile after
//                            the evaluator judged it, for the start stock levels L (decimal, comma separated): the
//                            26 stock words, a digest of each byte of a tile's two records, the tiles that
//                            changed, and the first bytes of the new settlers; with sites also the evaluator's
//                            sweep (as site) for the player who owns the territory, and the flag button's
//                            verdicts on it (as flag)
//   flag:N:S0,S1,S2          the flag button (0x442244, docs/rules/build-sites.md) on every tile of the map gen makes
//                            whose object has a size byte below 3, for a player without a castle: for each pair
//                            (node state, site) the evaluator leaves, how many tiles put a flag (the routine goes to
//                            0x4422c5) and how many refuse it (it goes to 0x44c768)
//   flaglimit:BYTES:SLOTS    the slot limit of the flag table (docs/rules/item-tables.md) for a game buffer of BYTES bytes
//                            (decimal; Platform_RunGame hands over 4194304): Game_Entry (0x41da10) up to Game_InitOnce, with the
//                            memory class and the limit it leaves at +0x258. Then the allocator (0x45d7ad) twice on a table whose
//                            last slot alone is free: each call's slot, or FULL. Then the flag pass (0x46414d) in the phases 0 to 31
//                            on a table that holds flags in the slots SLOTS (decimal, comma separated) alone: each slot's phases
//   flagput:N:S0,S1,S2:L:cx,cy:x,y;x,y;...[:LIMIT]
//                            the flag button (0x442244 with the placement 0x4422c5 to its end) on that map after a
//                            castle at cx,cy (0x442704), on each tile in turn without resetting between them: the
//                            outcome (PLACED or REFUSED), the evaluator's pair, the link word the node holds, the
//                            total of resource 1 (+0x4c), and the bytes the tile's attempt changed. LIMIT (decimal, 100
//                            without it) is the slot limit of the flag table. With it a line before the tiles lists the slots
//                            in use of the storage, building, and flag tables after the castle and how many map bytes the
//                            castle changed, and the run ends there where the castle took no flag slot
//   road:N:S0,S1,S2:L:cx,cy:x,y;x,y;...:sx,sy,D;sx,sy,D;...
//                            road drawing (docs/rules/roads.md) on that map after a castle at cx,cy (0x442704) and the
//                            flags the flag button (0x442244) puts on the listed tiles. Each road is a start flag sx,sy and
//                            a string D of directions 0 to 5 (east, south-east, south, west, north-west, north), and an
//                            optional fourth field 2 that holds the second pointer button (bit 3 of the view's flag byte). The road
//                            button's check (0x44b6e6 must say 1 or 2 on the start) and then, per direction, the cursor
//                            update (0x44b6ce, which leaves the mask of allowed directions at +0xd0 of the view) and the
//                            click step (0x443f62 to 0x44477f of the click handler 0x440c24, with the click on the node
//                            that direction leads to): the mask, the sound the step asks for (8 a step, 4 a refusal, 2 the
//                            finished road), the cursor, the length (+0xce), and the map bytes the step changed. A finished
//                            road also lists the bytes it changed in the flag table. The roads run one after the other on
//                            the same map. Directions after the road reached a flag are not run. A road whose first step goes
//                            back along a road that already leaves the start flag is CORRUPTED (the original tears the old
//                            road's bits off the map and counts the length to -1): the run restores the state before it.
//   roaddraw:SEED:COUNT      the three routines that draw a road's strip (0x428008 east, 0x428105 south-east, 0x4281cc
//                            south, docs/rules/roads.md) on COUNT cases drawn from a Java random generator seeded with SEED:
//                            a direction, a row position and a column position, and the height and the terrain byte of the
//                            node, its north, east, south, south-east, and west neighbours. Each line gives the inputs and what
//                            the routine hands to the textured fill (0x406120): the position, the mask entry, and the texture entry.
//   worker:N:S0,S1,S2:L:cx,cy:x,y;...:sx,sy,D;...:fx,fy,T:PASSES[:WARM[:sx,sy,D;...:AT]]
//                            the item tables' passes (docs/rules/settlers.md) on a game started as road starts it (castle at
//                            cx,cy, the flags, the roads), with a finished building of type T standing at the flag fx,fy on the
//                            node north-west of it. A pass is the retry scan 0x428728, the phase step, the flag slice 0x46414d,
//                            the building slice 0x42cb2d, and the settler slice 0x42f3d9, with the clock 8 units on. A line per pass lists the
//                            settlers, the building, and the storage item whose bytes changed (s<slot>=, b=, st=, in hex).
//                            WARM passes run before the building is placed; the roads after AT are built before pass AT.
//   wood:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES[:WARM[:LATEROADS:AT]]
//                            worker for the woodcutter (docs/rules/woodcutting.md): the passes also run the map object pass
//                            0x428d10 after 0x428728, as the main loop 0x4286d8 does, the hut node and its flag take the marks the castle leaves, and a line per pass also lists the object
//                            bytes that changed (o=x,y:old>new;...), the flag bytes (byte 0 of record A) that changed
//                            (fl=x,y:old>new;...), the lake details (byte 0 of record B) that changed (ld=x,y:old>new;...),
//                            the flag items of slots 0 to 15 that changed (f<slot>=), and
//                            the random generator's words (rng=) when they moved. A building of type 2 is the woodcutter's hut.
//                            worker, wood, and goods lines also carry m= as carrier does.
//   goods:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES[:WARM[:LATEROADS:AT[:PUT;PUT...[:SET;SET...]]]]
//                            wood: in a game that starts as the original's game start leaves its tables: flag slot 0 is the
//                            dummy the allocator 0x45d7ad takes at the end of MapGen_InitParams (0x421530), so the castle's
//                            flag is slot 1 (wood: has it in slot 0, where a destination word 0 means none, and no good ever
//                            leaves a flag). The PUT field lays goods on the places of a flag by hand before a pass,
//                            as the put of 0x436b46 lays them (docs/rules/goods.md): each PUT is PASS,PLACE,GOOD for the hut's
//                            flag, or PASS,PLACE,GOOD,SLOT for the flag of that slot. The SET field writes an object code into
//                            a node's object byte before a pass (bit 7 of the byte kept): each SET is PASS,X,Y,CODE with the
//                            code in decimal, as a stone heap's stage is set for the stonecutter's scenarios
//                            (docs/rules/stonecutting.md). A SET of the form pw@PASS,OFFSET,VALUE (not the click w@O,V of the construct verb) writes the player word at +OFFSET (decimal,
//                            negative for the tool weights at -0x80 to -0x70) to VALUE before a pass, as a click of the distribution panels does
//                            (docs/rules/distribution.md); the hinterland occupation is the player word at -4 (the byte at -4 and the byte at -3), and the castle's
//                            wanted defenders the word at 394 (docs/rules/military-settings.md). A SET of the form sj@PASS,SLOT,BYTE writes byte 0 of the settler of that slot (the job times 4, decimal) before a pass. A SET of the form bd@PASS,DISTANCE writes the two low bits of the status byte of the building under test (its enemy distance, 0 to 3) before a pass. A SET of the form k@PASS,GOOD,COUNT writes the castle storage's stock word of the
//                            good GOOD (the word at +4 + 2 * GOOD of the storage item, decimal) before a pass. A SET of the form lw@PASS,JOB,VALUE writes the list word of the job (the word at +0x42 + 2 * JOB of the castle's storage item, decimal) before a pass, 0 for a castle that holds no waiting settler of the job. A SET of the form ld@PASS,X0,Y0,X1,Y1,VALUE writes a lake detail
//                            (byte 0 of record B) into every node of the rectangle before a pass (docs/rules/fishing.md). A building of type 17 (the sawmill) or 12 (the farm) is a large building: its node takes
//                            the object code 3 and its item the pointer to its flag at +0xe that a built site leaves (0x43ef82),
//                            which its handler 0x42da0b reads (docs/rules/sawmilling.md). A building of type 15 (the mill) is a
//                            small building with the same pointer, which its handler 0x42e2a0 reads (docs/rules/milling.md); a building of type 16 (the baker) is a
//                            large building with it too, which its handler 0x42e37e reads (docs/rules/baking.md); a building of type 13 (the butcher) is a large building with
//                            the pointer too, which its handler 0x42e1b3 reads (docs/rules/butchering.md); a building of type 14 (the pig farm) is a large one with it, read by
//                            its handler 0x42e0fa (docs/rules/pig-farming.md); a building of type 0x12 (the iron smelter) or 0x17 (the gold smelter) is a large one with it, read by
//                            its handler 0x42de2e or 0x42df73 (docs/rules/smelting.md), a building of type 0x13 (the toolmaker) is a large one with it,
//                            read by its handler 0x42e522 (docs/rules/toolmaking.md), and a building of type 0x14 (the weaponsmith) is a large one with it, read by its handler 0x42e68c (docs/rules/weaponsmithing.md). The lines also list the castle's item
//                            (c=) where it changed, and the start lines the castle's item and the transport priorities
//                            (prio=, 32 bytes for the goods 0 to 31) that the flag exchange reads (0x43b054). Before the
//                            castle the verb runs 0x445570 on the player block, as the player setup of a new game (0x42055e)
//                            does, so the priorities hold the original's default ranks; it then runs 0x445643, which writes the evacuation order of the goods at +0x60
//                            (docs/rules/storehouse.md, "The switches"), and 0x445716, which writes the
//                            mines' food words at +0x140 to +0x146 (docs/rules/mining.md), 0x445752, which writes the
//                            player words at +0x148 to +0x150 (the high byte of the word at +0x148 is the rank a building site's
//                            request for planks starts from, docs/rules/construction-materials.md), and 0x44579c, which writes the
//                            words at +0x152 to +0x15a (the high byte of the word at +0x15a is the rank the mill's request for
//                            grain starts from, docs/rules/milling.md)
//   carrier:N:S0,S1,S2:L:cx,cy:x,y;...:sx,sy,D;...:PASSES[:sx,sy,D;...:AT]
//                            the passes of worker (docs/rules/carriers.md) on a game with a castle, flags, and roads and no
//                            building: what the flag slice does for the roads, and the carriers. A line per pass
//                            lists the settlers, the flags (f<slot>=, 70 bytes), and the storage item that changed, in hex. The
//                            roads after AT are built before pass AT. m= lists the nodes whose byte 1 of record B is not 0,
//                            as x,y:BB,FF with that byte and byte 0 of record A, when that set changed (a waiting carrier's
//                            mark, docs/rules/carriers.md).
//   draw:WINDOWS:CX,CY:VERB...
//                            the settler draw path (docs/rules/settlers.md) after the passes of carrier, wood, goods, home, remove, or construct in
//                            the windows, a verb of EmulateDraw.java (see its header); this script refuses it
//   home:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:SLOT[@x,y]:AT:PASSES[:STATE,MODE[:WATCH]]
//                            the passes of wood: (docs/rules/settlers.md) on a game with a castle, flags, and roads and no
//                            building, where before pass AT the settler of the slot SLOT is sent home as the teardown of a
//                            building sends the settlers inside it (0x461b77): its state byte (+0xa) is set to 0x1c and nothing else
//                            changes; with @x,y the settler's node (+4) is first set to that node, a stand-in for a settler out in
//                            the world (the original's teardown reaches settlers that stand on the building's node only). A line per
//                            pass lists the settler's 16 bytes (s=) when they changed, the node's settler word at the settler's
//                            node (n=), the random generator's words (rng=) when they moved, and the castle storage's list of waiting
//                            settlers (w=, the word of the settler's job, a settler slot or 0) when it changed. The game takes the building table's dummy
//                            first, as a real game's start does, so the castle is building slot 1. With STATE,MODE the settler takes that
//                            state byte and mode byte (+0xb) instead of 0x1c, to reach a branch the teardown does not (state 0x19 with
//                            mode 1 searches the spiral from its far end). With WATCH (a settler slot) the lines also list that
//                            settler's 16 bytes (o=) when they changed, for a settler the walk meets (a carrier on the road).
//   remove:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS[:SETS]]
//                            the removal clicks (docs/rules/removal.md) in a game that starts as the original's start leaves its
//                            tables (the dummies of the flag and building tables are taken and the default transport priorities
//                            written, as for goods, with the prio= start line): a castle at cx,cy, the
//                            flags, the roads, and the finished huts HUTS (fx,fy,T;..., the building of type T north-west of
//                            the flag fx,fy, with the marks the castle leaves as wood does). The passes of wood run; before the
//                            pass AT (a click written N=click, as 600=f@17,5, runs before the pass N instead) the CLICKS run in order,
//                            each the click handler's routine on a node: f:x,y the remove click
//                            0x4615cf (a flag by 0x462153, a building by 0x4617fd, anything else refused), x:x,y[,1] the take-down of the building on the
//                            node by 0x4617fd (with 1, bit 6 of byte 5 set first; the word +0x16e of the verb's castle stays 0, which names no settler) with no click handler (the castle's, as the capture of a castle runs it), r:x,y the road click
//                            0x462d88 (road take-down 0x462e1d), p:x,y the flag button 0x442244 (a flag put on a node of a road splits the road: docs/rules/roads.md), a:x,y the computer player's follow-up of a placed flag 0x4655d4 (a road that passes around the flag
//                            is led through it: docs/rules/computer-roads.md; the line says TAKEN or NONE), b:x,y[,T] the building placement 0x449a63 (object code 2, or the object code of the type T by the size table 0x42d307) after the check, c:x,y only the classification 0x44b6e6 (the class at +0x100 and
//                            +0x101 of the player), s:0,0 the classification of every tile of the territory, v:0,0 the same with the height the
//                            evaluator leaves (the word at +0x102), and l:x,y,H the heights of
//                            the node and its six neighbours set to H (the ground a digger leaves a large site), and k:G,N the castle
//                            storage's stock word of the good G set to N (a stock written by hand), and w:O,V the player word at +O set to V
//                            (a distribution setting written as the panels' click does, with O in decimal, 328 for +0x148), and y:x,y,S the
//                            worker's word (+0xa) of the building on the node x,y set to the settler slot S (a worker written by hand). The sound
//                            requests of the routines are skipped, and the line says which one was asked (8 flag, 0x4c building,
//                            2 road, 4 refusal). q:x,y,L stands a knight of player 1 of the level L on the flag x,y as an attacker of the verb
//                            capture, so that a capture can meet the flags, roads, and boatmen of this game. PUTS (PASS,FLAG,PLACE,GOOD,DEST;...) lay a good on a place of the flag of that slot
//                            before that pass, as goods does, with the destination word DEST. SETS (PASS,X,Y,CODE;...) write an object
//                            code into a node's object byte before that pass, as the SET field of goods does (a field ripe in the farmer's reach). A line per click and per pass lists
//                            what changed: the map bytes of flags, object, link, and the waiting carrier's mark (record B byte 1,
//                            i=5) (m=x,y:i=old>new), the heights of the nodes (h=x,y:old>new), the settlers (s<slot>=, 16
//                            bytes), the flag items (f<slot>=, 70 bytes), the building items (b<slot>=, 18 bytes), the storage item
//                            (st=), the counts of the tables (c=), the total of resource 1 (r1=), and the generator (rng=).
//                            d:x,y,D builds a road from the flag x,y along the directions D (0 east, 1 south-east, 2 south, 3 west, 4
//                            north-west, 5 north), as the road verb draws it; the line reports sound 2 for a road built and 4 for a refusal. The
//                            lines also list the nodes whose owner changed (o=x,y:old>new, the owner as 0 for nobody and 4 to 7 for the players 0 to 3)
//                            and the nodes player 0 owns (own=, hexadecimal) where the count moved. h:x,y,T stands a finished building of the
//                            type T north-west of the flag x,y, as HUTS does, but at the pass of the click.
//                            g:x,y the geologist's click (0x447d21 to the request 0x42bdab, docs/rules/geologist.md; the sound it asks for is
//                            2 for a sent geologist and 4 for a refusal); e:x,y,T places a second party's building of the type T (11, 21,
//                            or 22) as mission does, the party set up before its first; u:x,y,A runs the storage panel's button A (195 to 200: accept goods,
//                            refuse goods, empty goods out, accept settlers, refuse settlers, empty settlers out; the entries 0x447956 to 0x447ba6,
//                            docs/rules/storehouse.md, "The switches") on the storage whose building stands on the node x,y and lists the item's byte 1 and the
//                            flag's bytes +0x42 and +0x44 as item1=, f42=, and f44=; the SETS also take tr@PASS,X0,Y0,X1,Y1,VALUE, the terrain byte of
//                            every node of the rectangle (decimal), and the ld@ form writes a deposit byte as well as a lake detail
//   construct:...           remove: (the same arguments and lines) with the phase routine 0x42965c run at the last phase of each
//                            phase cycle, as Sim_StepPhase (0x4291c2) runs it while the clock runs (the lines of this family also list the storage items of
//                            the slots 1 to 7 as st1= to st7= where they changed): the castle's goods go out to the
//                            flags whose requests rank highest, and the pass draws once from the random generator. The state byte of settler
//                            slot 0 reads 0 for the call of 0x42965c, as the dummy of a real game holds it (docs/rules/storehouse.md, "The keeper")
//   mine:...                 construct: (the same arguments and lines) with the player's message slots and flag bytes listed where they changed
//                            (msg=slot:code@node;..., the node as the dword the message holds; pl=byte+2/byte+0x163, in hex), for the miner's
//                            work (docs/rules/mining.md). A SET of the form d@PASS,X,Y,VALUE writes the byte 0 of the node's record B, a deposit
//                            (the type in the top three bits, the amount in the low five), before the pass; its change shows as /4= in m=.
//   supply:N:S0,S1,S2:L:cx,cy:RATE:PASSES[:G,N;G,N...[:HUTS]]
//                            the settler supply (docs/rules/new-settlers.md) in a game that starts as the original's start leaves its
//                            tables (as remove), with a castle at cx,cy and no flag or road: before the castle the verb writes player 0's
//                            start parameters as Game_SetStartParams (0x468717) does for a free game (12, the level L, 40, the settler
//                            rate RATE, 0 to 40), the settler table's free count, share, and floor (+0x48, +0x4a, +0x58) as
//                            Map_SetGeometry (0x42195c) works them out for one player, and the player block as 0x42055e sets it
//                            (byte 2 bit 6, the period (60 - RATE) * 50 at +0x122, the countdown +0x120 at one period, the knight
//                            step 20000 at +0x124, the knight accumulator 0x8000 at +0x126, the knights owed +0x10c at 0) and byte 3
//                            bit 2. Each G,N sets the castle storage's stock word of
//                            the good G to N after the placement, as k@G,N of remove. The passes of home run, with Player_MakeSettlers
//                            (0x428a75) for the four player blocks after the object pass, as 0x4286d8 runs it, and
//                            Player_UpdateSettlerCaps (0x42a3f1) at the last phase, without the goods hand-out 0x42965c runs after it.
//                            The start line gives the period, the state, the free count, and the share and floor; a line per pass
//                            where a settler was made or the knights or the stock changed lists each new settler's 16 bytes
//                            (s<slot>=), the countdown, the knight accumulator, and the knights owed (timer=), the castle storage's
//                            stock of the goods 25 and 26 (goods=, decimal), and the generator's words (rng=). A last part HUTS (fx,fy,T[,o];...)
//                            stands finished buildings of the type T north-west of the flags fx,fy, as the click h of remove does (with o the building is Occupied, bit 4 of byte 5, and claims its land); the
//                            scenario setting down (PASS@X,Y;...) takes the building at the node down by 0x4617fd before the pass
//   territory:N:S0,S1,S2:STEPS
//                            the territory update (0x45e375, docs/rules/territory.md) on an empty map of the size N (the
//                            geometry gen:N:S0,S1,S2 sets, every node zeroed, so every node is nobody's) with four player
//                            blocks whose owned-node counts (+0x112) start at 0. STEPS are separated by ";": b:X,Y,TYPE,PLAYER,STATE[,s]
//                            writes a building into the next slot of the building table (the object code of the node, the
//                            building mark 0x42 in its flag byte, the slot in the node's link byte, the type and the player in
//                            item byte 4 (TYPE hexadecimal, with s the site bit 7 too), STATE in item byte 5); u:X,Y runs the update with the
//                            changed node X,Y. A line per update lists the owner counts of the four players (decimal) and the
//                            nodes whose owner the update changed, each as X,Y:OWNER (the top three bits of the height byte, 0 for
//                            nobody, 4 to 7 for the players 0 to 3), in the order of the node table. The takedown pass
//                            0x45ed5f runs where an owned node changes hands: build no object on such a node.
//   gold:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS
//                            the verb remove (below) with the phase routine running, which also lists the words of the players'
//                            blocks (docs/rules/military-gold.md): per pass the accumulators +0x17c, +0x178, +0x180, the words +0x184,
//                            +0x186, +0x188, the knight strength +0x11a, and the counts of knights by level (-0xe to -6). The click
//                            z@V,0 writes the word +0x5a (the share, decimal V); k@X,V sets the castle's stock of gold; the click
//                            kinds of remove (f@, e@) are as there.
//   knights:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS
//                            the verb gold without the phase routine: the passes run the knights' own routines (their promotion
//                            draws) and no hand-out, no gold request, and no morale step, so the generator is drawn by the
//                            knights alone. The lines list the words of gold as gold does; the morale words stay 0.
//   morale:G,C,T,K,A,W,O1,O2,O3
//                            the player routine 0x42b1ce alone for player 0 on words written into its block (hexadecimal): the
//                            accumulators +0x17c = G and +0x180 = C, the total of resource 1 T, the share K, the adjustment A, the
//                            strength W, and the other players' strengths O1 to O3. It prints the morale, the strength ratio, the
//                            gold total, and the accumulators the routine clears.
//   phase:P:COUNT:S0,S1,S2:B0;B1;B2;B3
//                            the phase routines of a game with a computer player (docs/rules/timing.md, 0x4293f6 and its three
//                            siblings, entered as the phase table at 0x4292ee enters them) at phase P (33 to 48) of a game of COUNT phases,
//                            from the generator words S0,S1,S2, with the player blocks B0 to B3 written as FLAGS/THRESHOLD (hexadecimal): the
//                            byte 2 of the block and the word +0x1ae. The executor's entry 0x46986d is stopped at, not run. It prints the phase
//                            the pass leaves (end=, hexadecimal), the player whose executor entry was called (exec=, - for none), and the
//                            generator words after the routines (rng=).
//   search:N:S0,S1,S2:CLASS:X,Y:PLAYER:FILL
//                            the ring searches of the computer opponent's survey (docs/rules/computer-survey.md, Ai_RunSearches 0x478f2b) on
//                            the map of the geometry gen:N:S0,S1,S2 sets, with every node rewritten from the number generator FILL
//                            (hexadecimal): s = s * 1103515245 + 12345 (32 bits), a draw is (s >> 16) & 0x7fff; per node in row-major
//                            order six draws r0 to r5 give the owner (r0 mod 5: 0 for nobody, else r0 mod 5 + 3), the road bits (the low
//                            6 bits of the flag byte: r1 >> 2 where r1 & 3 is 0, else 0), the terrain byte (r2 mod 15 in the 15 bytes of
//                            the verb), the object code (r3 mod 28 in the 28 codes of the verb) with bit 7 where r4 mod 6 is 0, and the
//                            byte 0 of record B (r5 >> 2 where r5 mod 3 is 0, else 0). A node whose object is 1, 2, 3, 4, or 0x7f holds
//                            the slot node mod 64 in the byte 0 of record B instead, and the building table holds 64 items with
//                            byte 4 = ((5 * slot + 2) mod 32) << 2 | slot & 3, with bit 7 where slot mod 4 is 3. The block of PLAYER holds
//                            the player number, the node X,Y (+0xfc, +0xfe) and the site class CLASS (+0x101), and its four counter arrays
//                            +0x1dc..+0x33b start with the words 0x1000 * (k + 1) + i (array k, word i). It prints the four arrays after the
//                            run (a0= to a3=, 44 hexadecimal words each, comma separated) and the object counter table (table=, 128 bytes).
//   actions:N:S0,S1,S2:CLASS:X,Y;X,Y;...:PLAYER:FILL[:EMPTY]
//                            the attack scorers of the survey (docs/rules/computer-survey.md, Ai_RunActions 0x4754b0): on the world of the verb
//                            search (EMPTY writes every node as zero), for each node X,Y in turn the ring searches 0x478f2b and then the nine
//                            scorers, which record into the goal lists at +0x434 (goal k at +0x434 + 48 k, eight entries of a word score and a
//                            dword (y << 16) | x). It prints the lists of the goals 26 to 34 after the last node (g26= to g34=, 48 bytes each) and the
//                            object counter table (table=, 128 bytes).
//   choose:N:S0,S1,S2:CLASS:X,Y;X,Y;...:PLAYER:FILL:EMPTY:MASK:F368,F3AC,F162[:SEED:LIMIT[:SETS]]
//                            the goal choice of the survey (docs/rules/computer-survey.md, Ai_ChooseGoal 0x47619e): on the world of the verb
//                            search (EMPTY is "empty" for a map of zero nodes, "own" for the random map with every node owned by PLAYER (owner 4 + PLAYER mod 4), else "-"), for each node X,Y in turn the ring searches 0x478f2b
//                            of the site class CLASS and then the goal choice with the goal mask MASK (hexadecimal, the register +8), which
//                            records into the goal lists at +0x434. F368, F3AC, and F162 (hexadecimal) are the player block's word +0x368,
//                            word +0x3ac, and byte +0x162. It prints the four counter arrays after the last node (a0= to a3=, 44 hexadecimal words each, as the verb search does) and the lists of the goals 0 to 25 (g0= to g25=, 48
//                            bytes each) and the object counter table (table=). With SEED and LIMIT (hexadecimal) the searches do not run:
//                            each of the 176 words of the four counter arrays is a draw of the generator of the verb search from SEED,
//                            mod LIMIT, before each node (the generator goes on from node to node), then each
//                            SET A.OFFSET=VALUE (hexadecimal, ; between them, array A, byte offset, word) of the optional last part is put.
//   update:N:S0,S1,S2:CHAR:RNG:PLAYER:FILL:MODE:BYTES:F368,F3AC,F162:CALLS
//                            the whole survey Ai_UpdatePlayer (0x474da3) CALLS times for PLAYER on the world of the verb search (MODE: own,
//                            empty, flat, none, enemy joined by +); see the method update for the fields and the lines it prints
//   entry:SETS               the build task's entry 0x469a7a on words of player 1's block (as the verb needs); its placement 0x46d832 and the survey
//                            0x474da3 are recorded and skipped; see the method entry
//   place:N:S0,S1,S2:CHAR:-:PLAYER:FILL:MODE:BYTES:F368,F3AC,F162:SETS:LISTS:OUTCOMES:GOAL
//                            the build task's placement 0x46d832 (docs/rules/computer-build.md) on the world of the verb update with the goal
//                            GOAL (decimal, the word +0x27a of the state); see the method place
//   executor:STATE:COUNT:TURNS[:THRESHOLD]   the executor's entry 0x46986d TURNS times on player 1's block (the words +0x1b4 and +0x1b6 in hexadecimal; THRESHOLD, the word +0x1b8, is then printed as thr=),
//                            the survey and the tasks recorded and skipped; prints state, count, and what ran for each turn
//   census:BUILDINGS:SETTLERS:STORAGES:OWED   the census task 0x474265; see the method census
//   review:CURSOR:BUILDINGS:NODES:WORDS   the building review 0x46aaca; see the method review
//   storereview:CURSOR:BUILDINGS:NODES:WORDS:STORE   the same review with the storehouse's item, its flag, and the player's word +0x1b2 set and printed;
//                            the storage searches 0x45d3ea and 0x45d09b recorded and skipped; see the method review
//   aiattack:RNG:WORDS:STOCK:LISTS:BUILDINGS:NODES:SETTLERS:COUNTED   the attack task 0x46c262; see the method aiattack
//   decay:ELAPSED:BLOCKS     the threshold decay 0x42a74a and 0x42a7ac; see the method decay (a block's optional fifth part is the word +0x1b8; b0= to b3= print it)
//   needs:ADDRS:SETS         the build task's need routines (0x470b74 to 0x473504) run alone on words of player 1's block; see the method needs
//   prune:CLASSES:NODES:LISTS   the pruning task 0x46bab8 on the site lists; see the method prune
//   cycle:N:S0,S1,S2:RNG:PASSES:PHASE:COMPUTERS[:FLAGS]   PASSES passes of the phase step on an empty world with computer players, FLAGS the count of the
//                            flag table; see the method cycle
//   seeded:N:S0,S1,S2:PLAYERS:PASSES:EVERY
//                            a free game on the map of gen:N:S0,S1,S2 with the start parameters PLAYERS, started by the original's own player setup, for PASSES
//                            whole passes: the castles the computer players' executor places and, every EVERY passes, the generator; see the method seeded
//   stats:PASSES:WINNER:CHANGES
//                            the statistics routine 0x425cb9 alone, called once in each of PASSES passes of 8 clock units; see the method stats
//   character:C
//                            the routine 0x420ba0 for the character C (decimal, 1 to 11) on a zeroed player block: it prints the six words
//                            it stores at +0x18e, +0x190, +0x192, +0x194, +0x196, and +0x198 (hexadecimal, words=).
//   warn:BLOCKS[:BUILDINGS]  the player check 0x42abac (docs/rules/emergency-program.md) on four player blocks written
//                            BYTE2/FLAGS/OWED/SLOTS/TIMER/STOCK/SET/COUNT (hexadecimal; OWED, SLOTS, STOCK, SET, and COUNT are comma lists: the
//                            owed planks and stones, the three first slots, the castle's planks and stones, the words +0x148 to +0x14e, and
//                            +0x1b0, +0x1b2, +0x170) and optional building items SLOT=36 hex digits;...; prints the blocks after the
//                            check and the messages posted (msgs=CODE@PLAYER)
//   sitepass:E:BLOCKS:SLOT:BUILDING:FLAG:RNG[:fail]
//                            the building pass's turn of one site (E p: 0x42d55f, E d: the digger entry 0x42d4a3) for player 1's block
//                            and the building item in the slot, with the flag item and the generator words; the requests and the
//                            take-down it calls are recorded (calls=req=JOB/TOOL,rm=X,Y); fail makes the request fail
//   toolmaker:BLOCKS:BUILDING:FLAG[:fail]
//                            the toolmaker's handler 0x42e522; prints the flag item and the calls
//   granite:BLOCKS:TYPE:PLAYER
//                            the start of a miner of a mine of the type (0x43dae0 to 0x43dbb9); prints the blocks
//   mineempty:BLOCKS:TYPE:PLAYER:WORD[:TIMER]
//                            the miner's stretch 9 (0x43463a) for a mine whose word at +0xc is WORD; prints the word and the take-down
//                            and message calls, how the stretch ended (end=ret: the turn ends; end=next: the loop runs the stretch its mode
//                            byte names) and the settler's 16 bytes after the stretch (settler=; the take-down is skipped, so it does not
//                            send the worker home)
//   makesettlers:BLOCKS      Player_MakeSettlers (0x428a75) for the four blocks; prints the blocks
//   distribute:OWNED:FRONT:STOCK   the distribution half 0x473795 of the settings task (docs/rules/computer-settings.md) for player 1: OWNED the dword
//                            +0x112, FRONT the byte -1 of the block (the front line's occupation and kept minimum), STOCK the 26 words +0x39c (a
//                            comma list); prints the nine tool weights (t=, -0x80 on) and the fourteen request words (r=, +0x140 on)
//   settings:RNG:BLOCK:BUILDINGS:SETTLERS:STORAGES   the military half 0x46cf43 of the settings task for player 1 (the draw, the surge, the
//                            recruiting 0x447770, the knights' level, the castle's defenders, the occupation bytes); see the method settings
//   recruit:COUNT:SETTLERS:STORAGES   the recruiting routine 0x447770 (the panel's make-knights buttons) for player 1; see the method recruit
//   disasm:ADDRESS:COUNT     the COUNT instructions from ADDRESS (hexadecimal); runs no game code, prints "EMU disasm ADDRESS TEXT"
//   mission:N:S0,S1,S2:L:cx,cy:BUILDINGS
//                            the placement of a mission enemy's buildings (docs/rules/military-buildings.md, "A second party's
//                            buildings"): a game started as supply starts it (the map, the item tables with their dummies, the castle of
//                            player 0 at cx,cy, the start level L), then the setup of the mission 6 branch of 0x41eeeb for player 1 before
//                            its first building (the seven nodes round the first building take the owner bits of player 1, 0xa0, the
//                            player block gets byte 2 bit 0, the word 1, the counts +0x112 = 7, +0x116 = 0x1d, +0x11a = 0, and the four
//                            bytes before it 0x44, as the same branch writes 0x40404040 before player 0's), and then for each building of BUILDINGS (x,y,T;..., T the building type 11, 21, or 22
//                            for the guard hut, the watchtower, or the large castle) the player's node (+0xfc, +0xfe) and the type (+0x27a)
//                            written as 0x41eeeb writes them and the start-of-mission placement 0x41f2d2 run. A line per building lists
//                            the evaluator's verdict before the placement (eval=NODE.SITE), the building's item bytes 0 to 13 (item=),
//                            the knights from the head of the list the building's word at 10 starts (knights=, the 16 bytes of each, the
//                            first listed the last created), the owned-node counts of the four players (counts=), the knight counts of
//                            player 1 (made=, the dword +0x11a, and held=, the word -0xe), and the nodes whose owner changed since the
//                            line before, each as X,Y:OWNER (4 to 7 for the players 0 to 3, 0 for nobody; changed=). A sixth part
//                            "dist" after BUILDINGS adds dist=: the enemy distance (the two low bits of item byte 5) of every castle
//                            and military building of the item table in table order, after the placement and its territory update
//                            (the rescan 0x45f154 and the scan 0x45f402, docs/rules/military-buildings.md, "The enemy distance"). The sixth
//                            part "distfirst" does the same but places the second party's buildings before the castle of player 0, so that
//                            the scan at the castle's placement (0x442704) reads the other party's land; its line "castle-placed" lists
//                            the distances after the castle (the buildings in table order). A seventh part PASSES runs that many passes of
//                            the item tables after the placement (the retry scan, the phase step, the flag slice, the building slice, and
//                            the settler slice) and an eighth part lists SETs pw@PASS,OFFSET,VALUE (player 1's word at +OFFSET, decimal,
//                            written before that pass). A line "pass=start" and a line per pass where it changed list b8= (byte 8 of each
//                            military building of player 1) and kn= (the state and mode bytes of each settler of player 1)
//   attack:N:S0,S1,S2:L:cx,cy:ENEMY:OWN:CLICK:COUNT:PASSES[:SETS]
//                            the attack of player 0 on a building of the second party (docs/rules/military-attack.md): a game started as
//                            mission starts it, with the second party's buildings ENEMY (x,y,T;..., as mission takes them) and then player 0's
//                            military buildings OWN (x,y,T[,LEVELS];..., placed by the start-of-mission placement 0x41f2d2 for player 0's block;
//                            LEVELS is one digit for each knight from the head of the building's list, the level written into the knight's
//                            job byte). SETS are written into player 0's block before the click: p0w@OFFSET,VALUE (a word), p0b@OFFSET,VALUE
//                            (a byte) and p0o@OFFSET,VALUE (bits or-ed into a byte), and the word nodefend, which clears the target's byte 12
//                            bit 0 before each pass so that state 0x2c posts no message (the bit sends no defender, docs/rules/military-fight.md), the offset decimal and negative for the bytes at -4 to -1 (the occupation and kept minima), for example
//                            p0b@2,2 for strong attackers. Two more SETs act on player 0's own buildings by their place in OWN (0 first): bo@INDEX,OFFSET,VALUE
//                            or-s bits into the byte at +OFFSET of the building's item (bo@0,5,32 sets bit 5 of byte 5, which makes the building no source of
//                            knights), and foe@INDEX stands a settler of player 1 (slot 100 of the settler table) on the building's flag, the settler the
//                            launch 0x44ad82 looks for there. Then CLICK x,y, the click on the building of the second party at that node: the original's
//                            click handler runs from the building lookup (0x443cf0) to its return, which opens the attack window (the screen
//                            0x14), counts the knights near by 0x444780, and sets the offered count. COUNT is how the window's count is changed
//                            before the Attack button 0x44ad2b runs: "offer" leaves it, a number presses the arrows (0x44acdc raises by one up to the
//                            knights offered, 0x44ab85 lowers by one) until it is reached, and "near", "far", "very", "all" press the four quick
//                            buttons (0x44abba, 0x44abef, 0x44ac31, 0x44ac80). The lines: placements as mission prints them (own=), dist=, the
//                            click's sound and the window's words (window=: sound, screen, target building, offer, listed buildings, then the
//                            counts near, far, very far, and the fourth group, and the total), the attack (launch=: sound, the offer left, then the
//                            16 bytes of each settler of player 0 in state 0x41, in table order, each followed by @ and its slot, and b8= of player 0's
//                            buildings), and per pass of PASSES
//                            where it changed the state: b8= and kn= (the 16 bytes of each settler of player 0 that is no knight inside a building)
//   fight:NAME:N:S0,S1,S2:L:cx,cy:BX,BY,T:AL,DLS,MORALE:PASSES[:MODE[:W0,W1,W2]]
//                            the fight of knights of different owners (docs/rules/military-fight.md): a game started as attack starts it,
//                            with the second party's building of the type T (11, 21, or 22) at BX,BY, cut to the defenders DLS (one digit
//                            for the level of each defender, from the head of the building's list; one digit with MODE field, where the
//                            defender is no building's knight). Player 0's knight of level AL stands on that building's flag in state 0x34
//                            (the attacker; bit 0 of the building's byte 12 is set as the launch sets it; MODE flag, the default), or with
//                            MODE field both knights walk in state 0x35, side by side, the attacker on the flag with its vector east and
//                            the defender east of it with its vector west. The two players' strengths and counts of knights hold only these
//                            knights, and the morale word (+0x184, hexadecimal MORALE) of both players is MORALE. The generator's words are
//                            W0,W1,W2 (hexadecimal) where given. Each pass runs the phase step and the turn routine 0x42fc81 for the
//                            knights at the pass whose phase is the slot modulo 16, as the settler slice 0x42f3d9 does (no other settler,
//                            no building slice, no flag slice), so the generator is drawn by these knights alone. The command prints the
//                            lines of a recording fixture and no "EMU" line: the header "# NAME fight:...", a line "start" (a= the
//                            attacker's knight, d=, d1=, ... the defenders from the head of the list; each knight as byte 0 and byte 1,
//                            ".", the state to byte 13, ".", the link word, ".", the node; land= the owner bits of the attacker's and
//                            the first defender's node, 4 to 7 for the players 0 to 3; counts= the strength and the knights by level of
//                            each player, strength "/" counts; b= the building's item bytes 4 to 10; rng= the generator's words), a line
//                            "pass=N" for each pass that changed a knight, a count, the building, or the generator (draws= the first word
//                            after each step of the pass, found by stepping the original's 0x466ade from the words before to the words
//                            after), and a line "end" with the winner (the player whose knights' weight all left the strength). The run
//                            ends at PASSES or after 200 quiet passes.
//   capture:NAME:N:S0,S1,S2:L:cx,cy:BUILDINGS:ATTACKERS:PASSES[:OPTIONS]
//                            the capture of a building and the races of the attackers that follow it (docs/rules/military-fight.md, "The
//                            capture"): a game started as attack starts it, with the second party's BUILDINGS (x,y,T[,KEEP[,GOLD]];...,
//                            the first is the target; T 11, 21, or 22; KEEP the knights left in the building, 0 for the target and all for
//                            another building by default, "e" for none and the occupied bit (byte 5 bit 4) cleared as well; GOLD the gold the
//                            building holds, in the high nibble of byte 9). ATTACKERS are knights of player 0 (L[@K];...): the one without
//                            @K stands on the target's flag in state 0x34, one with @K stands K nodes west of the flag in state 0x35 with its
//                            vector K east, so it arrives after the first. OPTIONS (comma separated): own (the target's owner bits become
//                            player 0's, a building that became the attackers' own), burn (bit 5 of the target's byte 5, a building marked
//                            as taken down), fill=N (the target's byte 8 holds N knights in its high nibble, with no knight behind them),
//                            worker (bit 6 of the target's byte 5, the worker inside, which the military handler's tail reads),
//                            computer (bits 7 and 6 of byte 2 of player 0's block, the computer mark; it also empties the list of captured
//                            flags at +0x1bc and prints it as the line clist=), clist (the same list and line without the mark: a person's capture),
//                            home=x/y/T/SENT (a building of player 0 with SENT knights outside, the attackers' home), raze@P (the home is
//                            taken down by 0x4617fd before pass P), p0b=OFFSET/VALUE (a byte of player 0's block, for example p0b=-4/68 for
//                            the occupation and kept bytes of a line), full=N (N passes of the whole simulation after the passes of the knights,
//                            the building slice and the castle's handlers among them), gtrace (the gold sums p0g= and the phase ph= in the
//                            lines of full=N), rng (with end or down@: a line "down rng=" with the generator's three words, the clock, and the
//                            knights of the table as slot:player.job.timer.stamp.state, at the take-down; with end the line "burned" ends in rng= with the generator's words at the end of the burn). The knights of player 1 and the attackers take their
//                            turns through 0x42fc81 at the pass whose phase is the slot modulo 16, as fight does; the timer of a knight
//                            inside a building is set to 60000, so that none promotes in the run. The command prints the lines of a
//                            recording fixture: the header "# NAME capture:...", a line "start" (the state of the watched knights, a, a1,
//                            ... the attackers and k<slot> each knight of player 1, as slot "@", byte 0 and byte 1 "." state and mode, the
//                            players' words p0= and p1= (own= the owned nodes, w= +0x116, str= the strength, cnt= the counts of knights by
//                            level, adj= +0x15e, tc= the type counts of the hut, the tower, and the large castle, g= the gold sums, m= the
//                            morale, b2= byte 2), res1= the game's gold, dist= the enemy distances), a line "pass=N" for each pass that
//                            changed the state or mode of a watched knight, and a line "end" with the same fields after the run, with
//                            owners0= and owners1= (the owner digit of each node within 8 of the target before and after, 17 rows from north
//                            to south separated by "/", 0 for nobody and 4 to 7 for the players 0 to 3), world= (the nodes within 8 of the
//                            target whose four bytes of record A changed other than the owner bits, x,y:before>after), bld= (each
//                            building item's bytes 4 to 17 that changed, slot:before>after), flag= (the bytes of the flags' items that
//                            changed, slot:offset=before>after), msg0= and msg1= (the messages of the players: code and node), fin= (the 16
//                            bytes of each watched knight) and set= (the 16 bytes of every other settler whose bytes changed).
//                            The attackers "-" are none. Options for a take-down (docs/rules/storehouse.md): down@PASS=X/Y takes the building at the node
//                            X,Y down with Building_Remove (0x4617fd) before that pass, and end runs passes of the whole simulation after the passes until
//                            the burning building's slot is free. With either, the lines "start down" (the building's slot, its stock, the settlers on its
//                            node as slot:job.state, res1= the total of resource 1 (+0x4c) before the take-down, and the owner's strength, castle bit, and job counts),
//                            "down" (freed= the settlers the loop 0x461b22 to 0x461c3e frees as slot:job:w=WEIGHT@PASS, escaped= those that leave,
//                            res1= the total after the take-down) and "burned" (the passes to the end of the burn, and the
//                            state of each settler of the node) follow. The building reported is the one the first down@ names, else the target.
//
// Scenario settings: a command may end in settings, each after a "#" (INV-0018: they belong to the command alone). The verbs that build their world
// through startWorld take them (the mini-world verbs census, settings, recruit, review, needs, distribute, and warn take stores; supply lists the words of every item as st= under stores).
//   #boatmen=coming          (the verbs remove, home, and worker) marks, after the roads of ROADS, both ends of every water road as expecting its carrier (bit 7 of byte +6 + the
//                            direction), so that no flag asks for a boatman
// A command whose verb drops a stores entry (an @ entry only capture applies), slots, dummy, or castle ends in an error, as do the search verbs, entry, and cycle given a setting.
//   #slots=N                 the slot limit of the storage table (+0x264), 100 by default
//   #dummy=settler           takes the slot 0 of the settler table before the castle, as MapGen_InitParams (0x421530) does, so the castle's keeper has slot 1
//   #castle=STOCK/WAITING    the storage of player 0's castle after its placement, STOCK and WAITING as in a stores entry (either may be
//                            empty; the value holds both, with the "/" between). The line "castle node=" lists the node, the item, and the waiting settlers.
//   #down=PASS@X,Y;...       (the verbs home and supply) takes the building at the node X,Y down with Building_Remove (0x4617fd) before the pass PASS, after the
//                            settler of the verb was sent home at its pass AT where PASS is AT
//   #switch=PASS@X,Y,A;...   (the verbs home, worker, wood, and goods) presses the storage panel's button A (195 to 200, as the click u@x,y,A of remove) on the
//                            storage whose building stands on the node X,Y before the pass PASS, and prints the line "switch=PASS@X,Y,A" with item1=, f42=,
//                            and f44= as that click does
//   #tr=X0,Y0,X1,Y1,VALUE;...  the terrain byte of every node of the rectangle (corners included, decimal, the lower triangle
//                            in the low nibble), written after the castle and before the flags and the roads, as a hand-drawn lake
//   #stats=on                (the verbs that run simulationPass, and seeded) runs the statistics routine 0x425cb9 at the end of each pass, as the main
//                            loop 0x425a10 does, and prints a line "stats" for each pass it recorded something in; see recordStatistics
//   #stores=ENTRY;ENTRY...   storages. ENTRY is HEAD/STOCK/WAITING/SWITCHES: HEAD X,Y[,PLAYER] a new finished storehouse with its flag at X,Y (the
//                            flag button of player 0 puts it where none stands), whose handler's first turn (0x42ecc7) and keeper's start (0x43cbac)
//                            run, or @X,Y the finished building at that node, which takes a storage item with no keeper; STOCK ENTRY=COUNT+... (the word
//                            at 6 plus twice the entry of the item); WAITING JOB=COUNT+... (each settler enters through 0x43cd06, 0x43cc5f for job 21,
//                            and takes a turn in state 1); SWITCHES FLAG42.FLAG44.ITEM1 in hexadecimal. The line "stores stood=" lists the result. In the
//                            mini world only the item stands, from slot 26 on (the line "stores mini").
//   airoad:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:SEARCH;SEARCH;...[:HUTS]
//                            the computer player's road code (docs/rules/computer-roads.md) on a game started as road starts it (castle at
//                            cx,cy, the flags, the roads, which are built silently), for the player of the castle. A SEARCH is KIND@x,y with
//                            the player words in hexadecimal after slashes, A4/A6/LIMIT/THRESHOLD/REFILL/BIT4 (+0x1a4, +0x1a6, +0x19c,
//                            +0x1ba, +0x1a8, and bit 4 of byte +3). KIND r runs the road search 0x46e00b from the node x,y; KIND f runs the flag
//                            search 0x46a599 on the flag of that node. The line "list" shows the candidates the search ends with (score,
//                            kind 0 flag or 1 building site, path as directions 0 to 5 from the start), a line "commit" each road the search
//                            hands to the commit 0x46f7cb (path, type, score) with the sign of its verdict and the map bytes and flag items the
//                            commit changed, and a line "done" the word +0x19e and the player words the search left. HUTS (optional,
//                            fx,fy,T;...) stand finished buildings of the type T north-west of the flags fx,fy before the searches, as
//                            the HUTS of remove do (type 9 a forester's hut, 12 a farm: the shapes the search's avoidance reads).
//   roadtask:N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:ENTRIES/CURSOR/W0/W21/RUNS[:HUTS]
//                            the roads-and-flags task 0x469db4 (docs/rules/computer-flag-roads.md) on the world airoad builds, RUNS times. ENTRIES
//                            are the captured list x,y;x,y (+0x1bc), CURSOR the dword +0x1a0, W0 and W21 the words +0x366 and +0x390 (hexadecimal).
//                            A run prints a line for each road search (the start and the player words), flag search (connect), flag
//                            placement (place), and commit it reaches, and a line "done" with how it ended (return or survey), the cursor, the
//                            list, and the changes of the run.
//   stockrows:x             the five rows of start stock numbers the placement interpolates (0x442e8a)
//   offsets:N:S0,S1,S2       the 295 masked node offsets Map_BuildNeighborOffsets (0x41f6a5) builds from the spiral table on the map of the
//                            size N, each a signed number of nodes from the node itself (the offsets the enemy scan 0x45f402 reads), and the
//                            map's width, for investigations (docs/rules/military-buildings.md, "The enemy distance")
//   opponents:S0,S1,S2       FreeGame_RandomizeOpponents (0x4692d4) for a free-game seed: the 20 setting bytes
//   peek:ADDRESS:COUNT       COUNT bytes of the program at the address (hexadecimal), for investigations
//
// Output lines start with "EMU " so that the caller can tell them from Ghidra's log. The commands count from 1. After
// the verb of the command N returns, the script prints "EMU command=N ended". A command that throws prints no such
// line. emulate.py exits 0 only where every command ended, and it leaves these lines out of its output. Otherwise it
// prints nothing on stdout and names the first command that did not end on stderr. EmulateDraw prints only "EMU draw "
// lines, so its output carries none of them.
//@category OpenSettlers
// simplicity: EmulatorHelper is deprecated for removal in Ghidra 12.1; the pcode emulator API replaces it
// when a Ghidra release drops it.

import java.math.BigInteger;
import java.nio.charset.StandardCharsets;

import ghidra.app.emulator.EmulatorHelper;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.lang.Register;

public class EmulateMapStart extends GhidraScript {

    protected static final long REGISTERS = 0x20000000L;
    protected static final long STATE = 0x20010000L;
    private static final long STACK = 0x20020000L;
    private static final long MACHINE_STACK = 0x20030000L;
    private static final long TEXT = 0x0067408dL;
    private static final long GROUP_TEXT = 0x00674a27L;

    private static final int RNG_0 = 0x212;
    private static final int RNG_1 = 0x214;
    private static final int RNG_2 = 0x216;
    private static final int SEED_0 = 0x364;
    private static final int MAP_SEED_0 = 0x1ee;

    protected EmulatorHelper emu;

    @Override
    protected void run() throws Exception {
        String[] commands = getScriptArgs();
        for (int index = 1; index <= commands.length; index++) {
            String command = commands[index - 1];
            int hash = command.indexOf('#');
            String settings = hash < 0 ? "" : command.substring(hash + 1);
            command = hash < 0 ? command : command.substring(0, hash);
            int colon = command.indexOf(':');
            String name = command.substring(0, colon);
            String rest = command.substring(colon + 1);
            emu = new EmulatorHelper(currentProgram);
            try {
                defaultSettings();
                scenarioSettings(settings);
                switch (name) {
                    case "rng" -> rng(rest);
                    case "steps" -> steps(rest);
                    case "parse" -> parse(rest);
                    case "show" -> show(rest);
                    case "mask" -> mask(rest);
                    case "gen" -> gen(rest);
                    case "site" -> site(rest);
                    case "castle" -> castle(rest);
                    case "territory" -> territory(rest);
                    case "offsets" -> offsets(rest);
                    case "flag" -> flag(rest);
                    case "flaglimit" -> flaglimit(rest);
                    case "flagput" -> flagput(rest);
                    case "road" -> road(rest);
                    case "airoad" -> airoad(rest);
                    case "roadtask" -> roadtask(rest);
                    case "roaddraw" -> roaddraw(rest);
                    case "worker" -> worker(rest, false);
                    case "wood" -> worker(rest, true);
                    case "goods" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        worker(rest, true);
                    }
                    case "carrier" -> carrier(rest);
                    case "draw" -> draw(rest);
                    case "home" -> {
                        reserveBuildingZero = true;
                        home(rest);
                    }
                    case "remove" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        remove(rest);
                    }
                    case "construct" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        phaseRoutine = true;
                        remove(rest);
                    }
                    case "mine" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        phaseRoutine = true;
                        reportMessages = true;
                        remove(rest);
                    }
                    case "gold" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        phaseRoutine = true;
                        reportGold = true;
                        remove(rest);
                    }
                    case "knights" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        reportGold = true;
                        remove(rest);
                    }
                    case "morale" -> morale(rest);
                    case "phase" -> phase(rest);
                    case "character" -> character(rest);
                    case "executor" -> executor(rest);
                    case "census" -> census(rest);
                    case "review" -> review(rest, false);
                    case "storereview" -> review(rest, true);
                    case "aiattack" -> aiattack(rest);
                    case "decay" -> decay(rest);
                    case "needs" -> needs(rest);
                    case "prune" -> prune(rest);
                    case "cycle" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        cycle(rest);
                    }
                    case "seeded" -> seeded(rest);
                    case "stats" -> stats(rest);
                    case "warn" -> warn(rest);
                    case "sitepass" -> sitepass(rest);
                    case "toolmaker" -> toolmaker(rest);
                    case "granite" -> granite(rest);
                    case "mineempty" -> mineempty(rest);
                    case "makesettlers" -> makesettlers(rest);
                    case "distribute" -> distribute(rest);
                    case "settings" -> settings(rest);
                    case "recruit" -> recruit(rest);
                    case "disasm" -> disasm(rest);
                    case "actions" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        actions(rest);
                    }
                    case "choose" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        choose(rest);
                    }
                    case "update" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        update(rest);
                    }
                    case "entry" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        entry(rest);
                    }
                    case "place" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        place(rest);
                    }
                    case "search" -> {
                        reserveFlagZero = true;
                        reserveBuildingZero = true;
                        search(rest);
                    }
                    case "supply" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        settlerSupply = true;
                        supply(rest);
                    }
                    case "mission" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        mission(rest);
                    }
                    case "attack" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        attack(rest);
                    }
                    case "fight" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        fight(rest);
                    }
                    case "capture" -> {
                        reserveFlagZero = true;
                        defaultPriorities = true;
                        reserveBuildingZero = true;
                        phaseRoutine = true;
                        capture(rest);
                    }
                    case "stockrows" -> stockrows();
                    case "peek" -> peek(rest);
                    case "opponents" -> opponents(rest);
                    case "tables" -> tables();
                    default -> throw new IllegalArgumentException("unknown command " + command);
                }
                requireSettingsApplied();
                // Only a verb that returns marks its command: a throw leaves it unmarked, and emulate.py fails the call.
                println("EMU command=" + index + " ended");
            } finally {
                emu.dispose();
            }
        }
    }

    /**
     * Sets every per-command setting to its default, so a command's verb alone decides its settings and no command takes a
     * setting of an earlier command of the launch (INV-0018). A field a verb sets for its run belongs here, and so does
     * clearing a list or an array that a final field holds.
     */
    protected void defaultSettings() {
        reserveFlagZero = false;
        defaultPriorities = false;
        reserveBuildingZero = false;
        phaseRoutine = false;
        reportMessages = false;
        reportGold = false;
        settlerSupply = false;
        supplyRate = 0;
        objectPass = false;
        castleOffAt = -1;
        beforeCastle = null;
        passesRun = 0;
        lastHut = 0;
        quietPlacement = false;
        worldTokens = java.util.Set.of();
        storesSetting = "";
        castleSetting = "";
        castleApplied = false;
        slotsSetting = -1;
        flagStoresApplied = false;
        nodeStoresApplied = false;
        slotsApplied = false;
        settlerDummy = false;
        settlerDummyApplied = false;
        downSetting = "";
        switchSetting = "";
        switchApplied = false;
        terrainSetting = "";
        terrainApplied = false;
        boatmenComing = false;
        boatmenApplied = false;
        statistics = false;
        statisticsApplied = false;
        settingsText = "";
        watches.clear();
    }

    /** The scenario setting "stores": see the header. Each entry is FLAG/STOCK/WAITING/SWITCHES or @NODE/STOCK/WAITING/SWITCHES. */
    private String storesSetting = "";

    /** Whether the verb of the command applied the flag entries, the @ entries, and the slot limit of the settings (a setting no verb applies is an error). */
    private boolean flagStoresApplied;
    private boolean nodeStoresApplied;
    private boolean slotsApplied;

    /** The scenario setting "castle": STOCK/WAITING of the castle's storage, and whether the verb of the command applied it. */
    private String castleSetting = "";
    private boolean castleApplied;

    /** The scenario setting "slots": the slot limit of the storage table (+0x264), or -1 for the default 100. */
    private int slotsSetting = -1;

    /** The scenario setting "dummy=settler": startWorld takes the settler table's slot 0 before the castle, and whether it did. */
    private boolean settlerDummy;
    private boolean settlerDummyApplied;

    /** The scenario setting "down" of the verb home: PASS@X,Y;... takes the building at the node X,Y down (0x4617fd) before that pass. */
    private String downSetting = "";

    /** The scenario setting "switch": PASS@X,Y,A;... presses the storage panel's button A on the storage at the node X,Y before that pass. */
    private String switchSetting = "";

    /** Whether the verb of the command runs the setting "switch" (a setting no verb applies is an error). */
    private boolean switchApplied;

    /** The text of the settings after the "#" of the command, for the header line a recording verb prints. */
    private String settingsText = "";

    /** The scenario setting "tr": see the header. */
    private String terrainSetting = "";

    private boolean terrainApplied;

    /** The scenario setting "boatmen=coming": see the header. */
    private boolean boatmenComing;

    private boolean boatmenApplied;

    /** The scenario setting "stats=on": see the header. */
    private boolean statistics;

    private boolean statisticsApplied;

    /** Reads the settings that follow a "#" in a command: stores=ENTRY;ENTRY... and slots=N. */
    private void scenarioSettings(String text) {
        settingsText = text;
        if (text.isEmpty()) {
            return;
        }
        for (String setting : text.split("#")) {
            String[] pair = setting.split("=", 2);
            if (pair.length < 2) {
                throw new IllegalArgumentException("setting " + setting + " has no =");
            }
            switch (pair[0]) {
                case "stores" -> {
                    for (String entry : pair[1].split(";")) {
                        if (entry.split("/", -1).length > 4) {
                            throw new IllegalArgumentException(
                                    "a stores entry takes HEAD/STOCK/WAITING/SWITCHES, not '" + entry + "'");
                        }
                    }
                    storesSetting = pair[1];
                }
                case "castle" -> {
                    // Any other count of fields would lose a part of the value with no error.
                    if (pair[1].split("/", -1).length != 2) {
                        throw new IllegalArgumentException("the setting castle takes STOCK/WAITING, not '" + pair[1] + "'");
                    }
                    castleSetting = pair[1];
                }
                case "slots" -> slotsSetting = Integer.parseInt(pair[1]);
                case "dummy" -> {
                    if (!pair[1].equals("settler")) {
                        throw new IllegalArgumentException("the setting dummy takes settler, not " + pair[1]);
                    }
                    settlerDummy = true;
                }
                case "down" -> downSetting = pair[1];
                case "switch" -> switchSetting = pair[1];
                case "tr" -> terrainSetting = pair[1];
                case "boatmen" -> {
                    if (!pair[1].equals("coming")) {
                        throw new IllegalArgumentException("the setting boatmen takes coming, not " + pair[1]);
                    }
                    boatmenComing = true;
                }
                case "stats" -> {
                    if (!pair[1].equals("on")) {
                        throw new IllegalArgumentException("the setting stats takes on, not " + pair[1]);
                    }
                    statistics = true;
                }
                default -> throw new IllegalArgumentException("unknown setting " + setting);
            }
        }
    }

    /** Throws where the command carries a stores entry or a slots setting that its verb dropped, as a recording made with it would be silently wrong. */
    private void requireSettingsApplied() {
        for (String entry : storesSetting.isEmpty() ? new String[0] : storesSetting.split(";")) {
            if (entry.startsWith("@") ? !nodeStoresApplied : !flagStoresApplied) {
                throw new IllegalArgumentException("the verb does not apply the stores entry " + entry);
            }
        }
        if (!castleSetting.isEmpty() && !castleApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting castle=" + castleSetting);
        }
        if (slotsSetting >= 0 && !slotsApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting slots=" + slotsSetting);
        }
        if (settlerDummy && !settlerDummyApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting dummy=settler");
        }
        if (boatmenComing && !boatmenApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting boatmen=coming");
        }
        if (statistics && !statisticsApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting stats=on");
        }
        if (!terrainSetting.isEmpty() && !terrainApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting tr=" + terrainSetting);
        }
        if (!switchSetting.isEmpty() && !switchApplied) {
            throw new IllegalArgumentException("the verb does not apply the setting switch=" + switchSetting);
        }
    }

    private void prepare() throws Exception {
        emu.writeRegister("EDI", REGISTERS);
        emu.writeRegister("ESP", MACHINE_STACK);
        emu.writeRegister("EBX", STATE);
        putInt(REGISTERS + 0x34, STATE);
        putInt(REGISTERS + 0x3c, STACK);
    }

    protected void putInt(long address, long value) throws Exception {
        emu.writeMemory(toAddr(address), new byte[] {(byte) value, (byte) (value >>> 8), (byte) (value >>> 16),
                (byte) (value >>> 24)});
    }

    protected void putWord(long address, int value) throws Exception {
        emu.writeMemory(toAddr(address), new byte[] {(byte) value, (byte) (value >>> 8)});
    }

    protected int getWord(long address) throws Exception {
        byte[] bytes = emu.readMemory(toAddr(address), 2);
        return (bytes[0] & 0xff) | ((bytes[1] & 0xff) << 8);
    }

    /** Prepares the registers and stores the three seed words in the game state. */
    private void putSeed(int[] seed) throws Exception {
        prepare();
        for (int i = 0; i < 3; i++) {
            putWord(STATE + SEED_0 + 2 * i, seed[i]);
        }
    }

    private int[] words(String list) {
        String[] parts = list.split(",");
        int[] words = new int[parts.length];
        for (int i = 0; i < parts.length; i++) {
            words[i] = Integer.parseInt(parts[i], 16);
        }
        return words;
    }

    /** Runs from start until the program counter reaches one of the stops; returns the stop it reached. */
    private long runTo(long start, long... stops) throws Exception {
        emu.writeRegister(emu.getPCRegister(), start);
        for (long stop : stops) {
            emu.setBreakpoint(toAddr(stop));
        }
        emu.run(monitor);
        if (emu.getLastError() != null) {
            throw new IllegalStateException("emulation failed: " + emu.getLastError());
        }
        BigInteger pc = emu.readRegister(emu.getPCRegister());
        for (long stop : stops) {
            if (pc.longValue() == stop) {
                return stop;
            }
        }
        throw new IllegalStateException("stopped at " + pc.toString(16));
    }

    private static String hex4(int word) {
        return String.format("%04X", word & 0xffff);
    }

    private void step(int[] state) throws Exception {
        putWord(STATE + RNG_0, state[0]);
        putWord(STATE + RNG_1, state[1]);
        putWord(STATE + RNG_2, state[2]);
        runTo(0x466ade, 0x466b93);
        state[0] = getWord(STATE + RNG_0);
        state[1] = getWord(STATE + RNG_1);
        state[2] = getWord(STATE + RNG_2);
    }

    private void rng(String rest) throws Exception {
        int[] state = words(rest);
        prepare();
        step(state);
        println("EMU rng in=" + rest.toUpperCase() + " out=" + hex4(state[0]) + "," + hex4(state[1]) + ","
                + hex4(state[2]));
    }

    private void steps(String rest) throws Exception {
        int colon = rest.indexOf(':');
        int count = Integer.parseInt(rest.substring(0, colon));
        int[] state = words(rest.substring(colon + 1));
        prepare();
        for (int i = 1; i <= count; i++) {
            step(state);
            println("EMU steps n=" + i + " out=" + hex4(state[0]) + "," + hex4(state[1]) + "," + hex4(state[2]));
        }
    }

    private void parse(String rest) throws Exception {
        prepare();
        emu.writeMemory(toAddr(TEXT), rest.getBytes(StandardCharsets.ISO_8859_1));
        long stop = runTo(0x467e12, 0x467f39, 0x467f49);
        if (stop == 0x467f49) {
            println("EMU parse in=" + rest + " REFUSED");
            return;
        }
        println("EMU parse in=" + rest + " words=" + hex4(getWord(STATE + SEED_0)) + ","
                + hex4(getWord(STATE + SEED_0 + 2)) + "," + hex4(getWord(STATE + SEED_0 + 4)));
    }

    private void show(String rest) throws Exception {
        putSeed(words(rest));
        // The four calls at 0x467841, 0x46786b, 0x467899 and 0x4678c1 hand one group each in [EDI+8]. Run each
        // group's call target up to the end of its four character stores instead of through the screen redraw.
        long[] calls = {0x467841, 0x46786b, 0x467899, 0x4678c1};
        long from = 0x467831;
        StringBuilder out = new StringBuilder("EMU show in=" + rest.toUpperCase());
        for (long call : calls) {
            runTo(from, call);
            int group = getWord(REGISTERS + 8);
            runTo(0x4678c7, 0x467941);
            String text = new String(emu.readMemory(toAddr(GROUP_TEXT), 4), StandardCharsets.ISO_8859_1);
            out.append(" group=").append(String.format("%03X", group)).append(":").append(text);
            from = call + 5;
        }
        println(out.toString());
    }

    private void mask(String rest) throws Exception {
        putSeed(words(rest));
        runTo(0x468b3d, 0x468ba8);
        println("EMU mask in=" + rest.toUpperCase() + " out=" + hex4(getWord(STATE + MAP_SEED_0)) + ","
                + hex4(getWord(STATE + MAP_SEED_0 + 2)) + "," + hex4(getWord(STATE + MAP_SEED_0 + 4)));
    }

    private static final long MAP = 0x21000000L;
    protected static final long RETURN = 0x41ee3bL;
    private static final int MAP_BUFFER = 0x24;
    private static final int WIDTH = 0x1c2;
    private static final int HEIGHT = 0x1c4;
    private static final int MAP_SEED_WORDS = 0x1ee;

    /** The instruction after each call in MapGen_Generate that ends a recorded step, with the step's name. */
    private static final long[] END_ADDRESS = {0x421749, 0x421761, 0x421774, 0x421779, 0x42178c, 0x42179f,
            0x4217b2, 0x4217c5, 0x4217d8, 0x4217eb,
            // MapGen_PlaceTerrainAndObjects (0x42336d): after each pass it calls, the 15 scatter passes singly
            0x423372, 0x423385, 0x423398, 0x4233ab, 0x4233be, 0x4233d1, 0x4233d6, 0x4233e9, 0x4233ee, 0x423401,
            0x423406, 0x423419, 0x42341e, 0x423423, 0x423428, 0x42343b, 0x423440, 0x423445, 0x42344a, 0x42344f,
            0x423462, 0x423475, 0x423488, 0x42349b, 0x4234ae,
            // MapGen_Generate: after MapGen_MarkWaterAdjacent and MapGen_CountResource1
            0x421803, 0x421808};
    private static final String[] END_NAME = {"Seed", "ClearMap", "SeedHeights", "SubdivideHeights",
            "LimitSlopes", "FillLakes", "LowerToWaterLevel", "ClassifyTerrain", "KeepMainLand", "ScaleHeights",
            "GradeWaterDepth", "SetShoreTerrain", "PlacePatches", "BlendPatchEdges", "MarkPeaks",
            "ScatterObjects1", "ScatterObjects2", "ScatterObjects3", "ScatterObjects4", "ScatterObjects5",
            "ScatterObjects6", "ScatterObjects7", "ScatterObjects8", "ScatterObjects9", "ScatterObjects10",
            "ScatterObjects11", "ScatterObjects12", "ScatterObjects13", "ScatterObjects14", "ScatterObjects15",
            "PlaceDeposits3", "PlaceDeposits2", "PlaceDeposits1", "PlaceDeposits4", "ResolveObjectOverlap",
            "MarkWaterAdjacent", "CountResource1"};
    /** The calls to MapGen_StepProgress (0x4218d8), which draws the progress bar; the harness skips them. */
    private static final long[] SKIP_CALL = {0x421757, 0x42176a, 0x421782, 0x421795, 0x4217a8, 0x4217bb,
            0x4217ce, 0x4217e1, 0x4217f4, 0x42337b, 0x42338e, 0x4233a1, 0x4233b4, 0x4233c7, 0x4233df, 0x4233f7,
            0x42340f, 0x423431, 0x423458, 0x42346b, 0x42347e, 0x423491, 0x4234a4, 0x4234b7};
    /** Game_Init's table of object sizes (0x41e640, set into +0xc8 by 0x41dbea) and the spiral table builder. */
    private static final long OBJECT_SIZES = 0x41e640L;
    private static final int OBJECT_SIZES_POINTER = 0xc8;
    private static final long SPIRAL_BUILDER = 0x41e726L;
    private static final int SPIRAL_POINTER = 0x80;
    private static final int RESOURCE_TOTAL = 0x4c;

    private void gen(String rest) throws Exception {
        generate(rest, true);
    }

    /**
     * The state a silent map generation leaves, by size and seed: the bytes it wrote and the registers. Static, so every
     * script instance of one Ghidra launch shares it: a batch generates each map once (about 17 s each).
     */
    private static final java.util.Map<String, Generated> GENERATED = new java.util.HashMap<>();

    private record Generated(int[] size, java.util.List<Address> starts, java.util.List<byte[]> bytes,
            java.util.List<Register> registers, java.util.List<BigInteger> values) {}

    /** Runs the map generation; with report it prints the digest lines, and it returns the width and height. */
    private int[] generate(String rest, boolean report) throws Exception {
        String[] parts = rest.split(":");
        String key = currentProgram.getExecutableSHA256() + ":" + Integer.parseInt(parts[0]) + ":"
                + rest.substring(rest.indexOf(':') + 1).toUpperCase();
        Generated cached = report ? null : GENERATED.get(key);
        if (cached != null) {
            // A copy: the emulator keeps the array it is handed as a page where the chunk starts on a page and fills it
            // (MemoryPageBank.setPage), so the command's writes would change the cache that later commands restore.
            for (int i = 0; i < cached.starts().size(); i++) {
                emu.writeMemory(cached.starts().get(i), cached.bytes().get(i).clone());
            }
            for (int i = 0; i < cached.registers().size(); i++) {
                emu.writeRegister(cached.registers().get(i), cached.values().get(i));
            }
            setGenerationBreakpoints();
            return cached.size().clone();
        }
        if (!report) {
            emu.enableMemoryWriteTracking(true);
        }
        int[] result = generateFresh(rest, report);
        if (!report) {
            java.util.List<Address> starts = new java.util.ArrayList<>();
            java.util.List<byte[]> bytes = new java.util.ArrayList<>();
            // The tracked set holds the emulated code's writes; the harness's own writes (prepare, the stores above, the
            // map fill) land in the block from REGISTERS to the machine stack and in the map.
            ghidra.program.model.address.AddressSet written = new ghidra.program.model.address.AddressSet(
                    emu.getTrackedMemoryWriteSet());
            written.addRange(toAddr(REGISTERS), toAddr(MACHINE_STACK + 0xffff));
            written.addRange(toAddr(MAP), toAddr(MAP + result[2] * 8L * result[1] - 1));
            for (ghidra.program.model.address.AddressRange range : written) {
                // The write set also holds p-code's scratch (unique) space, which no run carries over.
                if (!range.getMinAddress().getAddressSpace().isMemorySpace()) {
                    continue;
                }
                starts.add(range.getMinAddress());
                bytes.add(emu.readMemory(range.getMinAddress(), (int) range.getLength()));
            }
            java.util.List<Register> registers = new java.util.ArrayList<>();
            java.util.List<BigInteger> values = new java.util.ArrayList<>();
            for (Register register : currentProgram.getLanguage().getRegisters()) {
                if (register.isBaseRegister() && !register.isProcessorContext()) {
                    registers.add(register);
                    values.add(emu.readRegister(register));
                }
            }
            emu.enableMemoryWriteTracking(false);
            GENERATED.put(key, new Generated(result.clone(), starts, bytes, registers, values));
        }
        return result;
    }

    /** The breakpoints the generation leaves set, which a run from the stored state sets as well. */
    private void setGenerationBreakpoints() {
        for (long address : SKIP_CALL) {
            emu.setBreakpoint(toAddr(address));
        }
        for (long address : END_ADDRESS) {
            emu.setBreakpoint(toAddr(address));
        }
    }

    private int[] generateFresh(String rest, boolean report) throws Exception {
        String[] parts = rest.split(":");
        int size = Integer.parseInt(parts[0]);
        int[] seed = words(parts[1]);
        prepare();
        putWord(REGISTERS + 8, size);
        runTo(0x4685cf, 0x468620);
        int width = getWord(STATE + WIDTH);
        int height = getWord(STATE + HEIGHT);
        int bytes = height * 8 * width;
        byte[] fill = new byte[bytes];
        java.util.Arrays.fill(fill, (byte) 0xA5);
        emu.writeMemory(toAddr(MAP), fill);
        putInt(STATE + MAP_BUFFER, MAP);
        call(0x42195c);
        // MapGen_InitParams: only its first two stores (water level, lake radius) are run; it stops at 0x421546.
        runTo(0x421530, 0x421546);
        putInt(STATE + OBJECT_SIZES_POINTER, OBJECT_SIZES);
        call(SPIRAL_BUILDER);
        for (int i = 0; i < 3; i++) {
            putWord(STATE + MAP_SEED_WORDS + 2 * i, seed[i]);
        }
        if (report) {
            println("EMU gen size=" + size + " width=" + width + " height=" + height + " bits="
                    + getWord(STATE + 0x30) + " colmask=" + getWord(STATE + 0x32) + " rowmask="
                    + getWord(STATE + 0x34));
        }
        emu.writeRegister(emu.getPCRegister(), 0x4216e9);
        setGenerationBreakpoints();
        int recorded = 0;
        while (recorded < END_ADDRESS.length) {
            emu.run(monitor);
            if (emu.getLastError() != null) {
                throw new IllegalStateException("emulation failed: " + emu.getLastError());
            }
            long pc = emu.readRegister(emu.getPCRegister()).longValue();
            if (pc == END_ADDRESS[recorded]) {
                if (report) {
                    digest(END_NAME[recorded], size, width, height);
                }
                recorded++;
                if (recorded < END_ADDRESS.length) {
                    emu.step(monitor);
                }
            } else {
                emu.writeRegister(emu.getPCRegister(), pc + 5);
            }
        }
        return new int[] {size, width, height};
    }

    /** Runs the function at entry to its return: pushes a return address on the machine stack and stops there. */
    protected void call(long entry) throws Exception {
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        if (!watches.isEmpty()) {
            runWatched(entry);
            return;
        }
        runTo(entry, RETURN);
    }

    /** The instructions a call runs through and the callbacks that observe them, as runWatched lists; empty unless a verb watches. */
    private final java.util.Map<Long, Watch> watches = new java.util.HashMap<>();

    /** A callback on a watched instruction. */
    private interface Watch {
        void run() throws Exception;
    }

    /** Runs from entry to RETURN, running the callback of each watched instruction before the instruction itself. */
    private void runWatched(long entry) throws Exception {
        emu.writeRegister(emu.getPCRegister(), entry);
        emu.setBreakpoint(toAddr(RETURN));
        for (long address : watches.keySet()) {
            emu.setBreakpoint(toAddr(address));
        }
        try {
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    return;
                }
                Watch watch = watches.get(pc);
                if (watch == null) {
                    throw new IllegalStateException("stopped at " + Long.toHexString(pc));
                }
                watch.run();
                // simplicity: the breakpoint is cleared for one step so that the instruction runs; the same loop is silentRoad's.
                emu.clearBreakpoint(toAddr(pc));
                emu.step(monitor);
                emu.setBreakpoint(toAddr(pc));
            }
        } finally {
            for (long address : watches.keySet()) {
                emu.clearBreakpoint(toAddr(address));
            }
        }
    }

    private void digest(String pass, int size, int width, int height) throws Exception {
        String rng = " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + ","
                + hex4(getWord(STATE + RNG_2));
        if (pass.equals("Seed")) {
            println("EMU gen size=" + size + " pass=" + pass + rng);
            return;
        }
        byte[] map = emu.readMemory(toAddr(MAP), height * 8 * width);
        long[] hash = new long[6];
        java.util.Arrays.fill(hash, 0xcbf29ce484222325L);
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int a = y * 8 * width + x * 4;
                int b = a + 4 * width;
                // flags, height, terrain, lake, object (record A byte 3), resource (record B byte 0, as the lake)
                int[] at = {a, a + 1, a + 2, b, a + 3, b};
                for (int layer = 0; layer < 6; layer++) {
                    hash[layer] = (hash[layer] ^ (map[at[layer]] & 0xff)) * 0x100000001b3L;
                }
                // The rules note that no pass writes bytes 1 to 3 of record B (MapGen_PlaceDeposits reads byte 1).
                if (map[b + 1] != 0 || map[b + 2] != 0 || map[b + 3] != 0) {
                    throw new IllegalStateException("record B holds more than byte 0 at " + x + "," + y);
                }
            }
        }
        String total = "";
        if (pass.equals("CountResource1")) {
            total = " total=" + (getWord(STATE + RESOURCE_TOTAL) | (getWord(STATE + RESOURCE_TOTAL + 2) << 16));
        }
        println("EMU gen size=" + size + " pass=" + pass + rng
                + String.format(" flags=%016X height=%016X terrain=%016X lake=%016X object=%016X resource=%016X",
                        hash[0], hash[1], hash[2], hash[3], hash[4], hash[5])
                + total);
    }

    private static final long PLAYER = 0x22000000L;
    private static final long OFFSETS = 0x21800000L;
    private static final long TABLE18 = 0x23000000L;
    private static final int OFFSETS_POINTER = 0xc4;
    private static final int TABLE18_BASE = 0x9c;

    /**
     * The build-site evaluator (0x44b6e6) for a player without a castle on every tile of a generated map. The
     * command is site:N:S0,S1,S2 (the arguments of gen). A tile whose object has a size byte of 3 or more is
     * counted as skipped: the evaluator then reads the building and flag tables, which hold nothing here. The
     * other tiles give the triple the evaluator leaves in the player block (+0x100, +0x101, +0x102); the line
     * prints their FNV-1a digest in row-major order, the number of each (kind, site) pair, and the first valid
     * castle sites (kind 7, site 5) with the height the evaluator hands on.
     */
    private void site(String rest) throws Exception {
        int[] size = generate(rest, false);
        int width = size[1];
        int height = size[2];
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        putInt(STATE + TABLE18_BASE, TABLE18);
        call(0x41f6a5);
        putInt(REGISTERS + 0x30, PLAYER);
        println("EMU site size=" + size[0] + " width=" + width + " height=" + height + sweep(width, height, PLAYER, true, 5));
    }

    /**
     * Runs the evaluator (0x44b6e6) on every tile whose object has a size byte below 3 and describes the results:
     * the count of tiles judged and skipped, the number with the site value validSite (the first 16 are listed
     * with their height), the FNV-1a digest of the results in row-major order, and the count of each pair. With
     * fresh the player block is cleared before each tile (a player without a castle); otherwise it is left as
     * it is, apart from the position.
     */
    private String sweep(int width, int height, long player, boolean fresh, int validSite) throws Exception {
        byte[] sizes = emu.readMemory(toAddr(OBJECT_SIZES), 128);
        long hash = 0xcbf29ce484222325L;
        int evaluated = 0;
        int skipped = 0;
        int valid = 0;
        java.util.TreeMap<String, Integer> kinds = new java.util.TreeMap<>();
        StringBuilder first = new StringBuilder();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int object = emu.readMemory(toAddr(MAP + y * 8L * width + x * 4L + 3), 1)[0] & 0x7f;
                if ((sizes[object] & 0xff) >= 3) {
                    skipped++;
                    continue;
                }
                if (fresh) {
                    emu.writeMemory(toAddr(player), new byte[0x200]);
                }
                putWord(player + 0xfc, x);
                putWord(player + 0xfe, y);
                call(0x44b6e6);
                byte[] result = emu.readMemory(toAddr(player + 0x100), 4);
                int kind = result[0] & 0xff;
                int site = result[1] & 0xff;
                int level = (result[2] & 0xff) | ((result[3] & 0xff) << 8);
                if (site < 4) {
                    // The evaluator writes +0x102 only for the sites 4 and 5; an older value stays there.
                    level = 0;
                }
                for (int b : new int[] {kind, site, level & 0xff, level >> 8}) {
                    hash = (hash ^ b) * 0x100000001b3L;
                }
                evaluated++;
                kinds.merge(kind + "." + site, 1, Integer::sum);
                if (site == validSite && (kind == 7 || !fresh)) {
                    if (valid < 16) {
                        first.append(" ").append(x).append(",").append(y).append(",").append(level);
                    }
                    valid++;
                }
            }
        }
        StringBuilder histogram = new StringBuilder();
        kinds.forEach((key, count) -> histogram.append(" ").append(key).append(":").append(count));
        return " evaluated=" + evaluated + " skipped=" + skipped + " valid=" + valid
                + String.format(" digest=%016X", hash) + " kinds=" + histogram.toString().trim() + " first="
                + first.toString().trim();
    }

    private static final long RECORD = 0x24000000L;

    /**
     * The flag button (0x442244) on every tile whose object has a size byte below 3, for a player without a
     * castle. The command is flag:N:S0,S1,S2 (the arguments of gen). The routine reads the tile record through the
     * pointer at +0x20 of its state and the player through the pointer at +0x82 of that record; it runs the
     * evaluator and then goes to 0x4422c5 (the flag is put) or to 0x44c768 (it is refused). The run stops at
     * either, so that the placing routines do not run. The line gives, per pair (node state, site) the evaluator
     * left, the tiles that put a flag over the tiles judged.
     */
    private void flag(String rest) throws Exception {
        int[] size = generate(rest, false);
        int width = size[1];
        int height = size[2];
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        putInt(STATE + TABLE18_BASE, TABLE18);
        call(0x41f6a5);
        println("EMU flag size=" + size[0] + " width=" + width + " height=" + height
                + flagSweep(width, height, PLAYER, true));
    }

    /**
     * Runs the flag button on every tile whose object has a size byte below 3 and counts, per pair (node state,
     * site) the evaluator left, the tiles that put a flag over the tiles judged. With fresh the player block is
     * cleared before each tile, otherwise it is left as it is apart from the position.
     */
    private String flagSweep(int width, int height, long player, boolean fresh) throws Exception {
        byte[] sizes = emu.readMemory(toAddr(OBJECT_SIZES), 128);
        java.util.TreeMap<String, int[]> pairs = new java.util.TreeMap<>();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int object = emu.readMemory(toAddr(MAP + y * 8L * width + x * 4L + 3), 1)[0] & 0x7f;
                if ((sizes[object] & 0xff) >= 3) {
                    continue;
                }
                if (fresh) {
                    emu.writeMemory(toAddr(player), new byte[0x200]);
                }
                emu.writeMemory(toAddr(RECORD), new byte[0x100]);
                putInt(RECORD + 0x82, player);
                putInt(REGISTERS + 0x20, RECORD);
                putInt(REGISTERS + 0x30, player);
                putWord(player + 0xfc, x);
                putWord(player + 0xfe, y);
                long esp = emu.readRegister("ESP").longValue() - 4;
                emu.writeRegister("ESP", esp);
                putInt(esp, RETURN);
                long stop = runTo(0x442244, 0x4422c5, 0x44c768);
                emu.writeRegister("ESP", esp + 4);
                byte[] result = emu.readMemory(toAddr(player + 0x100), 2);
                String key = (result[0] & 0xff) + "." + (result[1] & 0xff);
                pairs.computeIfAbsent(key, k -> new int[2])[stop == 0x4422c5 ? 0 : 1]++;
            }
        }
        StringBuilder text = new StringBuilder();
        pairs.forEach((key, counts) -> text.append(" ").append(key).append(":").append(counts[0]).append("/")
                .append(counts[0] + counts[1]));
        return " pairs=" + text.toString().trim();
    }

    /** The slot limit of the flag table, its allocator at the limit, and the slots of the flag pass (flaglimit:BYTES:SLOTS). */
    private void flaglimit(String rest) throws Exception {
        String[] parts = rest.split(":");
        // Game_Entry keeps its registers and the game state at fixed addresses and takes the buffer's size and start there.
        long block = 0x674000L;
        prepare();
        emu.writeRegister("EDI", block);
        putInt(block, Long.parseLong(parts[0]));
        putInt(block + 0x20, TABLES);
        putInt(block + 0x24, PLAYERS);
        // The pointer to the loaded archive: the layout looks one of its rows up, and a row of zeros names no entry.
        zero(MAP, 0x1000);
        putInt(0x6812ecL, MAP);
        runTo(0x41da10, 0x41e6c0);
        long state = getInt(block + 0x34);
        int limit = getWord(state + 0x258);
        StringBuilder line = new StringBuilder("EMU flaglimit bytes=" + parts[0] + " class="
                + (emu.readMemory(toAddr(state + 0x30c), 1)[0] & 0xf) + " limit=" + limit);

        prepare();
        long bitmap = TABLES + 0x200000;
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, bitmap);
        putWord(STATE + 0x258, limit);
        putWord(STATE + 0x25e, limit - 1);
        zero(TABLES, limit * 70);
        zero(bitmap, limit / 8 + 8);
        for (int slot = 0; slot < limit - 1; slot++) {
            takeSlot(bitmap, slot);
        }
        for (int i = 0; i < 2; i++) {
            call(0x45d7ad);
            boolean full = emu.readRegister("SF").intValue() != 0;
            line.append(" allocate=").append(full ? "FULL" : Integer.toString(getWord(REGISTERS + 0x1c))).append("/count=")
                    .append(getWord(STATE + 0x25e));
        }

        zero(bitmap, limit / 8 + 8);
        String[] slots = parts[1].split(",");
        for (String slot : slots) {
            takeSlot(bitmap, Integer.parseInt(slot));
        }
        StringBuilder[] phases = new StringBuilder[slots.length];
        for (int i = 0; i < slots.length; i++) {
            phases[i] = new StringBuilder();
        }
        for (int phase = 0; phase < 32; phase++) {
            // Bit 7 of byte 4 asks for a turn of the flag's goods, and the turn clears it.
            for (String slot : slots) {
                emu.writeMemory(toAddr(TABLES + 70L * Integer.parseInt(slot) + 4), new byte[] {(byte) 0x80});
            }
            putWord(STATE + 0x26c, phase);
            call(0x46414d);
            for (int i = 0; i < slots.length; i++) {
                if (emu.readMemory(toAddr(TABLES + 70L * Integer.parseInt(slots[i]) + 4), 1)[0] >= 0) {
                    phases[i].append(phases[i].length() == 0 ? "" : ",").append(phase);
                }
            }
        }
        for (int i = 0; i < slots.length; i++) {
            line.append(" slot=").append(slots[i]).append("/phase=").append(phases[i].length() == 0 ? "-" : phases[i]);
        }
        println(line.toString());
    }

    /** Sets the bit of the slot in an item table's bitmap: the first slot of a byte is its top bit. */
    private void takeSlot(long bitmap, int slot) throws Exception {
        byte[] bits = emu.readMemory(toAddr(bitmap + slot / 8), 1);
        emu.writeMemory(toAddr(bitmap + slot / 8), new byte[] {(byte) (bits[0] | 0x80 >> slot % 8)});
    }

    /**
     * The flag button with the placement behind it (flagput:N:S0,S1,S2:L:cx,cy:x,y;x,y;...). It sets the game up as
     * castle: does, places the castle at cx,cy, and then runs the flag button (0x442244) for the player on each
     * tile in turn, keeping the map and the tables between tiles, so a later tile sees the flags of the earlier
     * ones. A tile the button hands to 0x44c768 (the error report) is REFUSED and changes nothing; otherwise the
     * placement runs to its end. Per tile it prints the evaluator's pair, the link word of the node, the total of
     * resource 1 (+0x4c), and the map bytes the attempt changed (the positions as castle-changes gives them).
     */
    private void flagput(String rest) throws Exception {
        String[] parts = rest.split(":");
        int[] size = generate(parts[0] + ":" + parts[1], false);
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putInt(STATE + 0x352, 2);
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        putInt(STATE + 0x78, PLAYERS + 0x9000);
        putInt(STATE + 0x7c, PLAYERS + 0x9400);
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, TABLES + 0x10000);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        putInt(STATE + 0xa8, TABLES + 0x30000);
        putInt(STATE + 0xa0, TABLES + 0x40000);
        putInt(STATE + 0xac, TABLES + 0x50000);
        putInt(STATE + 0xf0, TABLES + 0x60000);
        putInt(STATE + 0xf4, TABLES + 0x70000);
        zero(PLAYERS, 0xa000);
        zero(TABLES, 0x80000);
        for (int i = 0; i < 4; i++) {
            putWord(PLAYERS + 0x1000 + 0x2000 * i, i);
        }
        putWord(STATE + 0x258, parts.length > 5 ? Integer.parseInt(parts[5]) : 100);
        putWord(STATE + 0x25a, 100);
        putWord(STATE + 0x25c, 100);
        putWord(STATE + 0x264, 100);
        for (int offset : new int[] {0x25e, 0x260, 0x262, 0x266}) {
            putWord(STATE + offset, 0);
        }
        long player = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, player);
        String[] centre = parts[3].split(",");
        putWord(player + 0xfc, Integer.parseInt(centre[0]));
        putWord(player + 0xfe, Integer.parseInt(centre[1]));
        emu.writeMemory(toAddr(player + LEVEL), new byte[] {(byte) Integer.parseInt(parts[2])});
        call(0x44b6e6);
        byte[] first = emu.readMemory(toAddr(player + 0x100), 2);
        if ((first[0] & 0xff) != 7 || (first[1] & 0xff) != 5) {
            println("EMU flagput castle=" + parts[3] + " REFUSED");
            return;
        }
        byte[] bare = emu.readMemory(toAddr(MAP), bytes).clone();
        call(0x442704);
        if (parts.length > 5) {
            byte[] stands = emu.readMemory(toAddr(MAP), bytes);
            int written = 0;
            for (int i = 0; i < bytes; i++) {
                written += stands[i] == bare[i] ? 0 : 1;
            }
            println("EMU flagput limit=" + parts[5] + " castle=" + parts[3] + " storages=" + getWord(STATE + 0x266) + " buildings="
                    + getWord(STATE + 0x260) + " flags=" + getWord(STATE + 0x25e) + " written=" + written);
            if (getWord(STATE + 0x25e) == 0) {
                return;
            }
        }
        for (String tile : parts[4].split(";")) {
            String[] xy = tile.split(",");
            int x = Integer.parseInt(xy[0]);
            int y = Integer.parseInt(xy[1]);
            byte[] before = emu.readMemory(toAddr(MAP), bytes).clone();
            emu.writeMemory(toAddr(RECORD), new byte[0x100]);
            putInt(RECORD + 0x82, player);
            putInt(REGISTERS + 0x20, RECORD);
            putInt(REGISTERS + 0x30, player);
            putWord(player + 0xfc, x);
            putWord(player + 0xfe, y);
            emu.writeMemory(toAddr(player + 0x100), new byte[4]);
            long esp = emu.readRegister("ESP").longValue() - 4;
            emu.writeRegister("ESP", esp);
            putInt(esp, RETURN);
            long stop = runTo(0x442244, RETURN, 0x44c768);
            emu.writeRegister("ESP", esp + 4);
            byte[] result = emu.readMemory(toAddr(player + 0x100), 2);
            byte[] after = emu.readMemory(toAddr(MAP), bytes);
            StringBuilder changed = new StringBuilder();
            for (int ty = 0; ty < height; ty++) {
                for (int tx = 0; tx < width; tx++) {
                    int a = ty * 8 * width + tx * 4;
                    int b = a + 4 * width;
                    StringBuilder diff = new StringBuilder();
                    for (int i = 0; i < 8; i++) {
                        int at = (i < 4 ? a : b) + (i & 3);
                        if (after[at] != before[at]) {
                            diff.append("/").append(i).append("=").append(String.format("%02X>%02X",
                                    before[at] & 0xff, after[at] & 0xff));
                        }
                    }
                    if (diff.length() > 0) {
                        changed.append(" ").append(tx).append(",").append(ty).append(":").append(diff.substring(1));
                    }
                }
            }
            int b = y * 8 * width + 4 * width + x * 4;
            println("EMU flagput size=" + size[0] + " castle=" + parts[3] + " level=" + parts[2] + " tile=" + x + ","
                    + y + (stop == RETURN ? " PLACED" : " REFUSED") + " evaluator=" + (result[0] & 0xff) + "."
                    + (result[1] & 0xff) + " link=" + ((after[b] & 0xff) | ((after[b + 1] & 0xff) << 8))
                    + " resource1=" + getWord(STATE + RESOURCE_TOTAL) + " changes=" + changed.toString().trim());
        }
    }

    /** The sound requests inside the click step 0x443f62 to 0x44477f (the calls of 0x44fd5f) and the call of 0x42f7ea. */
    private static final long[] ROAD_SOUND_CALLS = {0x444079, 0x44439b, 0x444544, 0x4445b6, 0x444608, 0x444657,
            0x4446cb, 0x4446f6, 0x444716, 0x444743};
    private static final long ROAD_STEP = 0x443f62L;
    private static final long ROAD_DRAW_CALL = 0x4445a8L;
    private static final int ROAD_ITEMS = 64;
    private static final int ITEM_SIZE = 0x46;

    /**
     * road:N:S0,S1,S2:L:cx,cy:x,y;x,y;...:sx,sy,D;sx,sy,D;... runs road drawing (see the header). Prints, per road, a
     * line per step and a line for the outcome.
     */
    private void road(String rest) throws Exception {
        String[] parts = rest.split(":");
        int[] size = generate(parts[0] + ":" + parts[1], false);
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putInt(STATE + 0x352, 2);
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        putInt(STATE + 0x78, PLAYERS + 0x9000);
        putInt(STATE + 0x7c, PLAYERS + 0x9400);
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, TABLES + 0x10000);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        putInt(STATE + 0xa8, TABLES + 0x30000);
        putInt(STATE + 0xa0, TABLES + 0x40000);
        putInt(STATE + 0xac, TABLES + 0x50000);
        putInt(STATE + 0xf0, TABLES + 0x60000);
        putInt(STATE + 0xf4, TABLES + 0x70000);
        zero(PLAYERS, 0xa000);
        zero(TABLES, 0x80000);
        for (int i = 0; i < 4; i++) {
            putWord(PLAYERS + 0x1000 + 0x2000 * i, i);
        }
        putWord(STATE + 0x258, 100);
        putWord(STATE + 0x25a, 100);
        putWord(STATE + 0x25c, 100);
        putWord(STATE + 0x264, 100);
        for (int offset : new int[] {0x25e, 0x260, 0x262, 0x266}) {
            putWord(STATE + offset, 0);
        }
        long player = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, player);
        String[] centre = parts[3].split(",");
        putWord(player + 0xfc, Integer.parseInt(centre[0]));
        putWord(player + 0xfe, Integer.parseInt(centre[1]));
        emu.writeMemory(toAddr(player + LEVEL), new byte[] {(byte) Integer.parseInt(parts[2])});
        call(0x44b6e6);
        byte[] first = emu.readMemory(toAddr(player + 0x100), 2);
        if ((first[0] & 0xff) != 7 || (first[1] & 0xff) != 5) {
            println("EMU road castle=" + parts[3] + " REFUSED");
            return;
        }
        call(0x442704);
        emu.writeMemory(toAddr(RECORD), new byte[0x100]);
        putInt(RECORD + 0x82, player);
        putInt(REGISTERS + 0x20, RECORD);
        if (!parts[4].isEmpty()) {
            for (String tile : parts[4].split(";")) {
                String[] xy = tile.split(",");
                putWord(player + 0xfc, Integer.parseInt(xy[0]));
                putWord(player + 0xfe, Integer.parseInt(xy[1]));
                emu.writeMemory(toAddr(player + 0x100), new byte[4]);
                long esp = emu.readRegister("ESP").longValue() - 4;
                emu.writeRegister("ESP", esp);
                putInt(esp, RETURN);
                long stop = runTo(0x442244, RETURN, 0x44c768);
                emu.writeRegister("ESP", esp + 4);
                println("EMU road-flag size=" + size[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2]
                        + " tile=" + tile + (stop == RETURN ? " PLACED" : " REFUSED"));
            }
        }

        for (String road : parts[5].split(";")) {
            String[] fields = road.split(",");
            int sx = Integer.parseInt(fields[0]);
            int sy = Integer.parseInt(fields[1]);
            String dirs = fields[2];
            String label = "EMU road size=" + size[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2]
                    + " start=" + sx + "," + sy + " dirs=" + dirs;
            putWord(player + 0xfc, sx);
            putWord(player + 0xfe, sy);
            emu.writeMemory(toAddr(player + 0x100), new byte[4]);
            call(0x44b6e6);
            int kind = emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff;
            if (kind != 1 && kind != 2) {
                println(label + " START-REFUSED kind=" + kind);
                continue;
            }
            // The road button (0x440d23, action 0x18): road mode, the length starts at 0.
            // A fourth field "2" in the road spec sets bit 3 of the view's flag byte, which the pointer update sets while the
            // second pointer button is held (docs/rules/roads.md); the road mode itself never sets it.
            emu.writeMemory(toAddr(RECORD + 1), new byte[] {(byte) (fields.length > 3 && fields[3].equals("2") ? 0xcc : 0xc4)});
            putWord(RECORD + 0xce, 0);
            byte[] tablesBefore = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE).clone();
            byte[] mapAtStart = emu.readMemory(toAddr(MAP), bytes).clone();
            byte[] allPlayers = emu.readMemory(toAddr(PLAYERS), 0xa000).clone();
            byte[] allTables = emu.readMemory(toAddr(TABLES), 0x80000).clone();
            byte[] allState = emu.readMemory(toAddr(STATE), 0x1000).clone();
            byte[] allView = emu.readMemory(toAddr(RECORD), 0x100).clone();
            String outcome = "OPEN";
            for (int i = 0; i < dirs.length() && outcome.equals("OPEN"); i++) {
                int dir = dirs.charAt(i) - '0';
                call(0x44b6ce);
                int mask = emu.readMemory(toAddr(RECORD + 0xd0), 1)[0] & 0xff;
                int cx = getWord(player + 0xfc);
                int cy = getWord(player + 0xfe);
                int[][] delta = {{1, 0}, {1, 1}, {0, 1}, {-1, 0}, {-1, -1}, {0, -1}};
                int tx = (cx + delta[dir][0]) & (width - 1);
                int ty = (cy + delta[dir][1]) & (height - 1);
                putWord(REGISTERS + 8, tx);
                putWord(REGISTERS + 0xc, ty);
                byte[] before = emu.readMemory(toAddr(MAP), bytes).clone();
                StringBuilder sounds = new StringBuilder();
                boolean ended = false;
                long esp = emu.readRegister("ESP").longValue() - 4;
                emu.writeRegister("ESP", esp);
                putInt(esp, RETURN);
                emu.writeRegister(emu.getPCRegister(), ROAD_STEP);
                emu.setBreakpoint(toAddr(RETURN));
                emu.setBreakpoint(toAddr(ROAD_DRAW_CALL));
                for (long call : ROAD_SOUND_CALLS) {
                    emu.setBreakpoint(toAddr(call));
                }
                emu.setBreakpoint(toAddr(0x444534));
                while (true) {
                    emu.run(monitor);
                    if (emu.getLastError() != null) {
                        throw new IllegalStateException("emulation failed: " + emu.getLastError());
                    }
                    long pc = emu.readRegister(emu.getPCRegister()).longValue();
                    if (pc == RETURN) {
                        break;
                    }
                    if (pc == 0x444534) {
                        ended = true;
                        emu.step(monitor);
                    } else if (pc == ROAD_DRAW_CALL) {
                        emu.writeRegister(emu.getPCRegister(), pc + 5);
                    } else {
                        sounds.append(sounds.length() == 0 ? "" : "+").append(
                                (int) (emu.readMemory(toAddr(REGISTERS), 4)[0] & 0xff));
                        emu.writeRegister(emu.getPCRegister(), pc + 5);
                    }
                }
                emu.writeRegister("ESP", esp + 4);
                byte[] after = emu.readMemory(toAddr(MAP), bytes);
                println(label + " step=" + i + " dir=" + dir + " mask=" + String.format("%02X", mask) + " target=" + tx
                        + "," + ty + " sounds=" + sounds + (ended ? " END" : "") + " length=" + getWord(RECORD + 0xce)
                        + " cursor=" + getWord(player + 0xfc) + "," + getWord(player + 0xfe) + " changes="
                        + changes(before, after, width, height));
                if (getWord(RECORD + 0xce) == 0xffff) {
                    // A step back along a road that already leaves the start flag, before any step of this road:
                    // the original takes the existing road's bits off the map and counts the length down to -1
                    // (docs/rules/roads.md). The run goes on from the state before the road.
                    outcome = "CORRUPTED";
                } else if (ended) {
                    outcome = sounds.toString().endsWith("2") ? "BUILT" : "REFUSED-AT-END";
                } else if (sounds.toString().equals("4")) {
                    outcome = "STEP-REFUSED";
                }
            }
            if (outcome.equals("CORRUPTED")) {
                emu.writeMemory(toAddr(MAP), mapAtStart);
                emu.writeMemory(toAddr(PLAYERS), allPlayers);
                emu.writeMemory(toAddr(TABLES), allTables);
                emu.writeMemory(toAddr(STATE), allState);
                emu.writeMemory(toAddr(RECORD), allView);
            } else if (!outcome.equals("BUILT")) {
                // The road is still open, or a step was refused and left it open: the stand-in cancels it with the
                // road button again (0x440d23 calls 0x442002 in road mode).
                long esp = emu.readRegister("ESP").longValue() - 4;
                emu.writeRegister("ESP", esp);
                putInt(esp, RETURN);
                emu.setBreakpoint(toAddr(RETURN));
                emu.writeRegister(emu.getPCRegister(), 0x442002);
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                emu.writeRegister("ESP", esp + 4);
                if (outcome.equals("OPEN")) {
                    outcome = "CANCELLED";
                }
            }
            byte[] tablesAfter = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE);
            StringBuilder items = new StringBuilder();
            for (int i = 0; i < ROAD_ITEMS * ITEM_SIZE; i++) {
                if (tablesAfter[i] != tablesBefore[i]) {
                    items.append(" ").append(i / ITEM_SIZE).append(":").append(Integer.toHexString(i % ITEM_SIZE))
                            .append("=").append(String.format("%02X>%02X", tablesBefore[i] & 0xff, tablesAfter[i] & 0xff));
                }
            }
            byte[] mapNow = emu.readMemory(toAddr(MAP), bytes);
            println(label + " outcome=" + outcome + " view1=" + String.format("%02X",
                    emu.readMemory(toAddr(RECORD + 1), 1)[0] & 0xff) + " length=" + getWord(RECORD + 0xce)
                    + " roadchanges=" + changes(mapAtStart, mapNow, width, height) + " items=" + items.toString().trim());
        }
    }



    private static final long AI_BUFFER = 0x26000000L;

    /** A path (two dwords, three bits a step, the first step at the top) as directions 0 to 5, as the commit 0x46f7cb reads it. */
    private static String aiPath(long high, long low) {
        java.math.BigInteger value = java.math.BigInteger.valueOf(high & 0xffffffffL).shiftLeft(32)
                .or(java.math.BigInteger.valueOf(low & 0xffffffffL)).shiftLeft(1);
        StringBuilder out = new StringBuilder();
        for (int shift = 61; shift >= 0; shift -= 3) {
            int code = value.shiftRight(shift).intValue() & 7;
            if (code != 0 || out.length() > 0) {
                out.append(code - 1);
            }
        }
        return out.toString();
    }

    private String flagItems(byte[] before, byte[] after) {
        StringBuilder items = new StringBuilder();
        for (int i = 0; i < ROAD_ITEMS * ITEM_SIZE; i++) {
            if (after[i] != before[i]) {
                items.append(" ").append(i / ITEM_SIZE).append(":").append(Integer.toHexString(i % ITEM_SIZE)).append("=")
                        .append(String.format("%02X>%02X", before[i] & 0xff, after[i] & 0xff));
            }
        }
        return items.toString().trim();
    }

    private void airoad(String rest) throws Exception {
        String[] parts = rest.split(":");
        String label = "airoad size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        long player = PLAYERS + 0x1000;
        putInt(STATE + 0xb4, AI_BUFFER);
        putInt(STATE + 0xb8, AI_BUFFER + 0x10000);
        putInt(STATE + 0xbc, AI_BUFFER + 0x20000);
        zero(AI_BUFFER, 0x30000);
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                if (!silentRoad(width, road)) {
                    println("EMU " + label + " road=" + road + " NOT-BUILT");
                }
            }
        }
        if (parts.length > 7 && !parts[7].isEmpty()) {
            for (String hut : parts[7].split(";")) {
                String[] b = hut.split(",");
                standHut(label, width, height, Integer.parseInt(b[0]), Integer.parseInt(b[1]), Integer.parseInt(b[2]));
            }
        }
        putInt(REGISTERS + 0x30, player);
        int index = 0;
        for (String search : parts[6].split(";")) {
            index++;
            String[] head = search.split("@");
            String[] tail = head[1].split("/");
            String[] xy = tail[0].split(",");
            int sx = Integer.parseInt(xy[0]);
            int sy = Integer.parseInt(xy[1]);
            String text = label + " search=" + index + " " + search;
            putInt(REGISTERS + 0x30, player);
            putWord(player + 0xfc, sx);
            putWord(player + 0xfe, sy);
            putWord(player + 0x1a4, Integer.parseInt(tail[1], 16));
            putWord(player + 0x1a6, Integer.parseInt(tail[2], 16));
            putWord(player + 0x19c, Integer.parseInt(tail[3], 16));
            putWord(player + 0x1ba, Integer.parseInt(tail[4], 16));
            putWord(player + 0x1a8, Integer.parseInt(tail[5], 16));
            putWord(player + 0x19e, 0xffff);
            int byte3 = emu.readMemory(toAddr(player + 3), 1)[0] & 0xff;
            byte3 = Integer.parseInt(tail[6], 16) != 0 ? byte3 | 0x10 : byte3 & ~0x10;
            emu.writeMemory(toAddr(player + 3), new byte[] {(byte) byte3});
            long entry = 0x46e00b;
            if (head[0].equals("f")) {
                long link = getWord(MAP + (long) sy * 8 * width + (long) sx * 4 + 4L * width);
                putInt(REGISTERS + 0x20, TABLES + link * ITEM_SIZE);
                // The registers the caller 0x46a2a3 leaves: the column times 4 in [EDI], the row shifted by the width's bit length plus 2 in [EDI+4].
                putInt(REGISTERS, (long) sx * 4);
                putInt(REGISTERS + 4, (long) sy << (getWord(STATE + 0x30) + 2));
                StringBuilder requests = new StringBuilder();
                for (int i = 0; i < 12; i++) {
                    requests.append(" ").append(i).append(":").append(hex(TABLES + (long) i * ITEM_SIZE + 0x42, 1));
                }
                println("EMU " + label + " search=" + index + " requests=" + requests.toString().trim());
                entry = 0x46a599;
            }
            byte[] mapBefore = emu.readMemory(toAddr(MAP), bytes).clone();
            byte[] itemsBefore = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE).clone();
            boolean listed = false;
            long esp = emu.readRegister("ESP").longValue() - 4;
            emu.writeRegister("ESP", esp);
            putInt(esp, RETURN);
            emu.writeRegister(emu.getPCRegister(), entry);
            long[] stops = {RETURN, 0x46f57b, 0x46f6c6, 0x46f6cb};
            for (long stop : stops) {
                emu.setBreakpoint(toAddr(stop));
            }
            byte[] mapAt = mapBefore;
            byte[] itemsAt = itemsBefore;
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    break;
                }
                if (pc == 0x46f57b && !listed) {
                    listed = true;
                    long list = getInt(STATE + 0xbc);
                    StringBuilder entries = new StringBuilder();
                    for (int i = 0; i < 64; i++) {
                        int score = getWord(list + 4L * i);
                        if (score == 0xffff) {
                            break;
                        }
                        entries.append(" ").append(score).append("/").append(getWord(list + 4L * i + 2)).append("/")
                                .append(aiPath(getInt(list + 0x100 + 8L * i), getInt(list + 0x100 + 8L * i + 4)));
                    }
                    println("EMU " + text + " list=" + entries.toString().trim());
                } else if (pc == 0x46f6c6) {
                    mapAt = emu.readMemory(toAddr(MAP), bytes).clone();
                    itemsAt = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE).clone();
                    text = text + " commit path=" + aiPath(getInt(REGISTERS), getInt(REGISTERS + 4)) + " from="
                            + getWord(player + 0xfc) + "," + getWord(player + 0xfe) + " type=" + getWord(STATE + 0x248)
                            + " score=" + getWord(STATE + 0x24e);
                } else if (pc == 0x46f6cb) {
                    boolean failed = emu.readRegister("SF").intValue() != 0;
                    byte[] mapNow = emu.readMemory(toAddr(MAP), bytes);
                    byte[] itemsNow = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE);
                    println("EMU " + text + (failed ? " FAILED" : " BUILT") + " changes=" + changes(mapAt, mapNow, width, height)
                            + " items=" + flagItems(itemsAt, itemsNow));
                    text = label + " search=" + index + " " + search;
                }
                emu.step(monitor);
            }
            emu.writeRegister("ESP", esp + 4);
            println("EMU " + label + " search=" + index + " " + search + " done=" + String.format("%04X", getWord(player + 0x19e))
                    + " a4=" + String.format("%04X", getWord(player + 0x1a4)) + " lim=" + String.format("%04X",
                    getWord(player + 0x19c)) + " thr=" + String.format("%04X", getWord(player + 0x1ba)) + " a6="
                    + String.format("%04X", getWord(player + 0x1a6)) + " at=" + getWord(player + 0xfc) + "," + getWord(player + 0xfe)
                    + " changes=" + changes(mapBefore, emu.readMemory(toAddr(MAP), bytes), width, height) + " items="
                    + flagItems(itemsBefore, emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE)));
        }
    }

    /**
     * The roads-and-flags task 0x469db4 on a game started as airoad starts it. REST is N:S0,S1,S2:L:cx,cy:FLAGS:ROADS:SETUP[:HUTS] with
     * SETUP = ENTRIES/CURSOR/W0/W21/RUNS: ENTRIES the captured list x,y;x,y (+0x1bc), CURSOR the dword +0x1a0, W0 and W21 the words
     * +0x366 and +0x390 (hexadecimal), RUNS the number of runs. The lines show the entry points the task reaches in order.
     */
    private void roadtask(String rest) throws Exception {
        String[] parts = rest.split(":");
        String label = "roadtask size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        long player = PLAYERS + 0x1000;
        putInt(STATE + 0xb4, AI_BUFFER);
        putInt(STATE + 0xb8, AI_BUFFER + 0x10000);
        putInt(STATE + 0xbc, AI_BUFFER + 0x20000);
        zero(AI_BUFFER, 0x30000);
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                if (!silentRoad(width, road)) {
                    println("EMU " + label + " road=" + road + " NOT-BUILT");
                }
            }
        }
        String[] setup = parts[6].split("/");
        if (parts.length > 7 && !parts[7].isEmpty()) {
            for (String hut : parts[7].split(";")) {
                String[] b = hut.split(",");
                standHut(label, width, height, Integer.parseInt(b[0]), Integer.parseInt(b[1]), Integer.parseInt(b[2]));
            }
        }
        putInt(REGISTERS + 0x30, player);
        StringBuilder geometry = new StringBuilder();
        for (int i = 0; i < 0x44; i += 4) {
            geometry.append(" ").append(Integer.toHexString(i)).append("=").append(hex(STATE + i, 4));
        }
        println("EMU " + label + " geometry" + geometry);
        for (int i = 0; i < 8; i++) {
            putInt(player + 0x1bc + 4L * i, 0xffffffffL);
        }
        if (!setup[0].isEmpty()) {
            int i = 0;
            for (String entry : setup[0].split(";")) {
                String[] xy = entry.split(",");
                putWord(player + 0x1bc + 4L * i, Integer.parseInt(xy[0]));
                putWord(player + 0x1bc + 4L * i + 2, Integer.parseInt(xy[1]));
                i++;
            }
        }
        putInt(player + 0x1a0, Long.parseLong(setup[1], 16));
        putWord(player + 0x366, Integer.parseInt(setup[2], 16));
        putWord(player + 0x390, Integer.parseInt(setup[3], 16));
        int runs = Integer.parseInt(setup[4]);
        long[] stops = {RETURN, 0x474da3, 0x46e00b, 0x46a599, 0x4422c5, 0x46f6c6, 0x46f6cb};
        for (int run = 1; run <= runs; run++) {
            String text = label + " run=" + run;
            byte[] mapBefore = emu.readMemory(toAddr(MAP), bytes).clone();
            byte[] itemsBefore = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE).clone();
            byte[] mapAt = mapBefore;
            byte[] itemsAt = itemsBefore;
            long esp = emu.readRegister("ESP").longValue() - 4;
            emu.writeRegister("ESP", esp);
            putInt(esp, RETURN);
            emu.writeRegister(emu.getPCRegister(), 0x469db4);
            for (long stop : stops) {
                emu.setBreakpoint(toAddr(stop));
            }
            String ended = "return";
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    break;
                }
                if (pc == 0x474da3) {
                    ended = "survey";
                    break;
                }
                if (pc == 0x46e00b) {
                    println("EMU " + text + " search at=" + getWord(player + 0xfc) + "," + getWord(player + 0xfe) + " words="
                            + String.format("%04X/%04X/%04X/%04X/%04X", getWord(player + 0x1a4), getWord(player + 0x19c),
                            getWord(player + 0x1ba), getWord(player + 0x1a8), getWord(player + 0x19e)));
                } else if (pc == 0x46a599) {
                    long x = getInt(REGISTERS) >> 2;
                    long y = getInt(REGISTERS + 4) >> (getWord(STATE + 0x30) + 2);
                    println("EMU " + text + " connect at=" + (x & 0xffff) + "," + y);
                } else if (pc == 0x4422c5) {
                    println("EMU " + text + " place at=" + getWord(player + 0xfc) + "," + getWord(player + 0xfe));
                } else if (pc == 0x46f6c6) {
                    mapAt = emu.readMemory(toAddr(MAP), bytes).clone();
                    itemsAt = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE).clone();
                    text = text + " commit path=" + aiPath(getInt(REGISTERS), getInt(REGISTERS + 4)) + " from="
                            + getWord(player + 0xfc) + "," + getWord(player + 0xfe) + " type=" + getWord(STATE + 0x248)
                            + " score=" + getWord(STATE + 0x24e);
                } else if (pc == 0x46f6cb) {
                    boolean failed = emu.readRegister("SF").intValue() != 0;
                    byte[] mapNow = emu.readMemory(toAddr(MAP), bytes);
                    byte[] itemsNow = emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE);
                    println("EMU " + text + (failed ? " FAILED" : " BUILT") + " changes=" + changes(mapAt, mapNow, width, height)
                            + " items=" + flagItems(itemsAt, itemsNow));
                    text = label + " run=" + run;
                }
                emu.step(monitor);
            }
            for (long stop : stops) {
                emu.clearBreakpoint(toAddr(stop));
            }
            emu.writeRegister("ESP", esp + 4);
            StringBuilder list = new StringBuilder();
            for (int i = 0; i < 8; i++) {
                list.append(" ").append(hex(player + 0x1bc + 4L * i, 4));
            }
            println("EMU " + label + " run=" + run + " done ended=" + ended + " cursor=" + hex(player + 0x1a0, 4) + " list="
                    + list.toString().trim() + " at=" + getWord(player + 0xfc) + "," + getWord(player + 0xfe) + " changes="
                    + changes(mapBefore, emu.readMemory(toAddr(MAP), bytes), width, height) + " items="
                    + flagItems(itemsBefore, emu.readMemory(toAddr(TABLES), ROAD_ITEMS * ITEM_SIZE)));
        }
    }

    private static final int CLOCK = 0x206;
    private static final int ELAPSED = 0x284;
    private static final int PHASE = 0x26c;
    private static final int PHASE_COUNT = 33;

    /** Starts a game as road does: the map, the item tables, the castle, and the flags; returns width, height. */
    private int[] startWorld(String[] parts, String label) throws Exception {
        int[] size = generate(parts[0] + ":" + parts[1], false);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putInt(STATE + 0x352, 2);
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        putInt(STATE + 0x78, PLAYERS + 0x9000);
        putInt(STATE + 0x7c, PLAYERS + 0x9400);
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, TABLES + 0x10000);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        putInt(STATE + 0xa8, TABLES + 0x30000);
        putInt(STATE + 0xa0, TABLES + 0x40000);
        putInt(STATE + 0xac, TABLES + 0x50000);
        putInt(STATE + 0xf0, TABLES + 0x60000);
        putInt(STATE + 0xf4, TABLES + 0x70000);
        zero(PLAYERS, 0xa000);
        zero(TABLES, 0x80000);
        for (int i = 0; i < 4; i++) {
            putWord(PLAYERS + 0x1000 + 0x2000 * i, i);
        }
        putWord(STATE + 0x258, 100);
        putWord(STATE + 0x25a, 100);
        putWord(STATE + 0x25c, 100);
        putWord(STATE + 0x264, slotsSetting < 0 ? 100 : slotsSetting);
        slotsApplied = true;
        for (int offset : new int[] {0x25e, 0x260, 0x262, 0x266}) {
            putWord(STATE + offset, 0);
        }
        long player = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, player);
        if (defaultPriorities) {
            call(0x445570);
            // The evacuation order of the goods (+0x60 to +0x79), which the phase routine reads for a storage that empties its goods out.
            call(0x445643);
            call(0x445716);
            call(0x445752);
            call(0x44579c);
            // The nine tool weights at -0x80 to -0x70 (docs/rules/distribution.md), which the toolmaker's work reads.
            call(0x4457e6);
            // The player setup (0x42055e) stores 0x10, 0x21, 0x32, 0x43 in the four bytes before the player block: the occupation
            // settings (high nibble) a military building reads by its enemy distance (0x42f0d5, docs/rules/military-buildings.md).
            emu.writeMemory(toAddr(player - 4), new byte[] {0x10, 0x21, 0x32, 0x43});
        }
        if (phaseRoutine) {
            // The clock step (+0x1fe, 2.0 while the clock runs) that the phase 32 routine tests.
            putInt(STATE + 0x1fe, 0x20000);
            // The three work buffers the searches use (+0xb4 and +0xb8 the queues, +0xbc the list the phase routine builds): the
            // other verbs leave the pointers 0, which the routine would use for all three at once.
            putInt(STATE + 0xb4, 0x26000000L);
            putInt(STATE + 0xb8, 0x26010000L);
            putInt(STATE + 0xbc, 0x26020000L);
            zero(0x26000000L, 0x30000);
        }
        String[] centre = parts[3].split(",");
        putWord(player + 0xfc, Integer.parseInt(centre[0]));
        putWord(player + 0xfe, Integer.parseInt(centre[1]));
        emu.writeMemory(toAddr(player + LEVEL), new byte[] {(byte) Integer.parseInt(parts[2])});
        call(0x44b6e6);
        byte[] first = emu.readMemory(toAddr(player + 0x100), 2);
        if ((first[0] & 0xff) != 7 || (first[1] & 0xff) != 5) {
            println("EMU " + label + " castle=" + parts[3] + " REFUSED");
            return null;
        }
        if (reserveFlagZero) {
            call(0x45d7ad);
        }
        if (reserveBuildingZero) {
            putInt(REGISTERS + 0x20, 0);
            call(0x45da8f);
        }
        if (settlerDummy) {
            // The dummy of 0x421530: the first slot, its job, player, state, and timer 0 and its node no node.
            putInt(REGISTERS + 0x20, 0);
            call(0x45e121);
            zero(TABLES + 0x40000, 16);
            putInt(TABLES + 0x40000 + 4, 0xffffffffL);
            settlerDummyApplied = true;
        }
        if (settlerSupply) {
            startSettlerSupply(player, Integer.parseInt(parts[2]));
        }
        if (beforeCastle != null) {
            Step step = beforeCastle;
            beforeCastle = null;
            step.run();
            putInt(REGISTERS + 0x30, player);
        }
        call(0x442704);
        emu.writeMemory(toAddr(RECORD), new byte[0x100]);
        putInt(RECORD + 0x82, player);
        putInt(REGISTERS + 0x20, RECORD);
        fillCastle();
        writeTerrain();
        if (!parts[4].isEmpty()) {
            putFlags(parts[4]);
        }
        standStores(false);
        return size;
    }

    /** Writes the terrain bytes of the scenario setting "tr" (byte 2 of record A). */
    private void writeTerrain() throws Exception {
        terrainApplied = true;
        for (String entry : terrainSetting.isEmpty() ? new String[0] : terrainSetting.split(";")) {
            String[] rectangle = entry.split(",");
            for (int y = Integer.parseInt(rectangle[1]); y <= Integer.parseInt(rectangle[3]); y++) {
                for (int x = Integer.parseInt(rectangle[0]); x <= Integer.parseInt(rectangle[2]); x++) {
                    long node = getInt(STATE + MAP_BUFFER) + ((((long) y << getWord(STATE + 0x30)) + x) * 4) + 2;
                    emu.writeMemory(toAddr(node), new byte[] {(byte) Integer.parseInt(rectangle[4])});
                }
            }
        }
    }

    private void expectBoatmenWhereSet() throws Exception {
        if (boatmenComing) {
            expectBoatmen();
            boatmenApplied = true;
        }
    }

    /** The scenario setting "boatmen": a direction with a road (byte +3) and no land road (byte +4) is a water road's. */
    private void expectBoatmen() throws Exception {
        for (int slot = 0; slot < ROAD_ITEMS; slot++) {
            long item = TABLES + (long) slot * ITEM_SIZE;
            int water = emu.readMemory(toAddr(item + 3), 1)[0] & ~emu.readMemory(toAddr(item + 4), 1)[0];
            for (int direction = 0; direction < 6; direction++) {
                if ((water >> direction & 1) != 0) {
                    byte length = emu.readMemory(toAddr(item + 6 + direction), 1)[0];
                    emu.writeMemory(toAddr(item + 6 + direction), new byte[] {(byte) (length | 0x80)});
                }
            }
        }
    }

    /** Presses the flag button of player 0 on each tile "x,y;x,y" in turn, as startWorld does after the castle. */
    private void putFlags(String tiles) throws Exception {
        long player = PLAYERS + 0x1000;
        for (String tile : tiles.split(";")) {
            String[] xy = tile.split(",");
            putWord(player + 0xfc, Integer.parseInt(xy[0]));
            putWord(player + 0xfe, Integer.parseInt(xy[1]));
            emu.writeMemory(toAddr(player + 0x100), new byte[4]);
            long esp = emu.readRegister("ESP").longValue() - 4;
            emu.writeRegister("ESP", esp);
            putInt(esp, RETURN);
            runTo(0x442244, RETURN, 0x44c768);
            emu.writeRegister("ESP", esp + 4);
        }
    }

    // The sawmill's building type, a large building (size table 0x42d307).
    private static final int SAWMILL = 17;

    // The boat builder's building type, a small building whose handler (0x42e429) reads the flag pointer at +0xe.
    private static final int BOAT_BUILDER = 3;

    // The mill's building type, a small building (size table 0x42d307) whose handler (0x42e2a0) reads the flag pointer too.
    private static final int MILL = 15;
    // The farm's building type, a large building (size table 0x42d307): its node takes the object code 3, which the farmer's search for a
    // node to sow reads on the six nodes around a candidate (0x433b35).
    private static final int FARM = 0xc;
    // The butcher's building type, a large building whose handler (0x42e1b3) reads the flag pointer at +0xe too.
    private static final int BUTCHER = 0xd;

    // The baker's building type, a large building (size table 0x42d307) whose handler (0x42e37e) reads the flag pointer too.
    private static final int BAKER = 16;

    // The pig farm's building type, a large building (size table 0x42d307) whose handler (0x42e0fa) reads the flag pointer too.
    private static final int PIG_FARM = 14;

    // The iron smelter's and the gold smelter's building types, large buildings whose handlers (0x42de2e, 0x42df73) read the flag pointer too.
    private static final int IRON_SMELTER = 0x12;
    private static final int GOLD_SMELTER = 0x17;

    // The toolmaker's building type, a large building whose handler (0x42e522) reads the flag pointer too.
    private static final int TOOLMAKER = 0x13;

    // The weaponsmith's building type, a large building whose handler (0x42e68c) reads the flag pointer too.
    private static final int WEAPONSMITH = 0x14;

    // The military types: the guard hut (small), the watchtower and the large castle (large); their handlers (0x42ef4c, 0x42efd0, 0x42f054)
    // read the flag pointer at +0xe of the item only with status bit 6, which a knight's entry sets, so it is set as for the food types.
    private static final int GUARD_HUT = 0xb;
    private static final int WATCHTOWER = 0x15;
    private static final int LARGE_CASTLE = 0x16;

    // The four mines (types 5 to 8), small buildings of the size 0 whose handlers (0x42dab6 to 0x42dd50) read the flag pointer at +0xe of the
    // item with the worker inside, as the food types' do.
    private static boolean isMine(int type) {
        return type >= 5 && type <= 8;
    }

    private static boolean isMilitary(int type) {
        return type == GUARD_HUT || type == WATCHTOWER || type == LARGE_CASTLE;
    }

    // What a placed building holds beyond the small building's: the object code at the node (2 for a small building, 3 for a large one such as the sawmill, the farm, the baker,
    // the butcher's shop, and the pig farm, its top bit kept) and, for the sawmill, the mill, the boat builder, the baker, the butcher's shop, the pig farm, the iron and gold smelters, the military buildings, and the four mines (types 5 to 8), the flag pointer a building holds at +0xe once its site is built
    // (0x43ef82), through which the handlers (0x42da0b, 0x42e429, 0x42e2a0, 0x42e37e, 0x42e1b3, 0x42e0fa, 0x42de2e, 0x42df73, 0x42dab6 to 0x42dd50) keep their request's rank.
    private void markBuilding(int type, long item, long flag, long codeAddress) throws Exception {
        if (type == SAWMILL || type == MILL || type == BAKER || type == BUTCHER || type == PIG_FARM || type == IRON_SMELTER || type == GOLD_SMELTER || type == TOOLMAKER || type == WEAPONSMITH || type == BOAT_BUILDER || isMilitary(type) || isMine(type)) {
            putInt(item + 0xe, flag);
        }
        emu.writeMemory(toAddr(codeAddress), new byte[] {(byte) ((emu.readMemory(toAddr(codeAddress), 1)[0] & 0x80) | (type == SAWMILL || type == FARM || type == BAKER || type == BUTCHER || type == PIG_FARM || type == IRON_SMELTER || type == GOLD_SMELTER || type == TOOLMAKER || type == WEAPONSMITH || type == WATCHTOWER || type == LARGE_CASTLE ? 3 : 2))});
    }

    /** Draws one road as road does, silently: a start flag and its directions; returns whether it was built. */
    private boolean silentRoad(int width, String road) throws Exception {
        long player = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, player);
        putInt(REGISTERS + 0x20, RECORD);
        String[] fields = road.split(",");
        putWord(player + 0xfc, Integer.parseInt(fields[0]));
        putWord(player + 0xfe, Integer.parseInt(fields[1]));
        emu.writeMemory(toAddr(player + 0x100), new byte[4]);
        call(0x44b6e6);
        int kind = emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff;
        if (kind != 1 && kind != 2) {
            println("EMU road-start-refused kind=" + kind);
            return false;
        }
        emu.writeMemory(toAddr(RECORD + 1), new byte[] {(byte) 0xc4});
        putWord(RECORD + 0xce, 0);
        int[][] delta = {{1, 0}, {1, 1}, {0, 1}, {-1, 0}, {-1, -1}, {0, -1}};
        int height = getWord(STATE + HEIGHT);
        boolean built = false;
        for (int i = 0; i < fields[2].length() && !built; i++) {
            int dir = fields[2].charAt(i) - '0';
            call(0x44b6ce);
            int cx = getWord(player + 0xfc);
            int cy = getWord(player + 0xfe);
            putWord(REGISTERS + 8, (cx + delta[dir][0]) & (width - 1));
            putWord(REGISTERS + 0xc, (cy + delta[dir][1]) & (height - 1));
            long esp = emu.readRegister("ESP").longValue() - 4;
            emu.writeRegister("ESP", esp);
            putInt(esp, RETURN);
            emu.writeRegister(emu.getPCRegister(), ROAD_STEP);
            emu.setBreakpoint(toAddr(RETURN));
            emu.setBreakpoint(toAddr(ROAD_DRAW_CALL));
            for (long call : ROAD_SOUND_CALLS) {
                emu.setBreakpoint(toAddr(call));
            }
            emu.setBreakpoint(toAddr(0x444534));
            StringBuilder sounds = new StringBuilder();
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    break;
                }
                if (pc == 0x444534) {
                    built = true;
                    emu.step(monitor);
                } else if (pc == ROAD_DRAW_CALL) {
                    emu.writeRegister(emu.getPCRegister(), pc + 5);
                } else {
                    sounds.append((int) (emu.readMemory(toAddr(REGISTERS), 4)[0] & 0xff));
                    emu.writeRegister(emu.getPCRegister(), pc + 5);
                }
            }
            emu.writeRegister("ESP", esp + 4);
            built = built && sounds.toString().endsWith("2");
        }
        return built;
    }

    protected String hex(long address, int length) throws Exception {
        byte[] bytes = emu.readMemory(toAddr(address), length);
        StringBuilder out = new StringBuilder();
        for (byte b : bytes) {
            out.append(String.format("%02X", b & 0xff));
        }
        return out.toString();
    }

    /**
     * worker:N:SEED:L:cx,cy:x,y;...:sx,sy,D;...:fx,fy,T:PASSES[:K] runs the original's building and settler passes
     * (0x42cb2d and 0x42f3d9, one call each per pass, the flags' pass 0x46414d left out) on a game started as road
     * starts it (castle at cx,cy, the flags, the roads), with a finished building of type T (the type byte is T
     * shifted left by 2) standing at the flag fx,fy, on the node north-west of the flag. Each pass advances the clock
     * (+0x206) by 8 units and the phase (+0x26c) by one, as 0x4291c2 does. A line per pass lists the settlers and
     * the building whose bytes changed since the pass before, as hexadecimal bytes; PASSES is the number of passes.
     */
    protected void worker(String rest, boolean wood) throws Exception {
        objectPass = wood;
        String[] parts = withoutCastleOff(rest.split(":"));
        String label = "worker size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        int height = size[2];
        long player = PLAYERS + 0x1000;
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                println("EMU " + label + " road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
            }
        }
        String markSeen = "";
        String ownSeen = "";
        String storeSeen = "";
        String slotsSeen = "";
        java.util.Map<Integer, String> otherItems = new java.util.HashMap<>();
        int clock = 0;
        expectBoatmenWhereSet();
        putWord(STATE + PHASE, 0);
        int warm = parts.length > 8 ? Integer.parseInt(parts[8]) : 0;
        for (int pass = 0; pass < warm; pass++) {
            clock += 8;
            simulationPass(clock);
        }
        String[] b = parts[6].split(",");
        int fx = Integer.parseInt(b[0]);
        int fy = Integer.parseInt(b[1]);
        int type = Integer.parseInt(b[2]);
        int bits = getWord(STATE + 0x30);
        int nx = (fx - 1) & (width - 1);
        int ny = (fy - 1) & (height - 1);
        long node = (((long) ny << bits) + nx) * 4;
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long fnode = (((long) fy << bits) + fx) * 4;
        int flagSlot = getWord(layerA + layerB + fnode);
        long flag = TABLES + (long) ITEM_SIZE * flagSlot;
        putInt(REGISTERS + 0x20, 0);
        call(0x45da8f);
        int slot = getWord(REGISTERS + 0x1c);
        long item = getInt(REGISTERS + 0x24);
        emu.writeMemory(toAddr(item), new byte[0x12]);
        putInt(item, node);
        emu.writeMemory(toAddr(item + 4), new byte[] {(byte) (type << 2)});
        putWord(item + 6, flagSlot);
        putInt(flag + 0x34, item);
        emu.writeMemory(toAddr(flag + 4), new byte[] {(byte) (emu.readMemory(toAddr(flag + 4), 1)[0] | 0x40)});
        putWord(layerA + layerB + node, slot);
        markBuilding(type, item, flag, layerA + node + 3);
        if (wood) {
            // The marks the castle's placement leaves at its node and its flag (docs/rules/settlers.md): the woodcutter's
            // walk avoids a node marked 0x40, so the hut's node is one it may not step onto. **Inferred:** these two writes
            // are made by hand to match the engine's stand-in, not by the original's placement code; no run backs the marks
            // (open lead in docs/milestones/m3-first-loop.md).
            emu.writeMemory(toAddr(layerA + node), new byte[] {(byte) (emu.readMemory(toAddr(layerA + node), 1)[0] | 0x42)});
            emu.writeMemory(toAddr(layerA + fnode), new byte[] {(byte) (emu.readMemory(toAddr(layerA + fnode), 1)[0] | 0x10)});
        }
        println("EMU " + label + " building slot=" + slot + " item=" + hex(item, 0x12) + " flagslot=" + flagSlot
                + " flag=" + hex(flag, ITEM_SIZE));
        int passes = Integer.parseInt(parts[7]);
        byte[] settlers = emu.readMemory(toAddr(TABLES + 0x40000), 16 * 64).clone();
        byte[] building = emu.readMemory(toAddr(item), 0x12).clone();
        byte[] storage = emu.readMemory(toAddr(TABLES + 0x60000), 120).clone();
        println("EMU " + label + " pass=start settlers=" + getWord(STATE + 0x262) + " s15=" + hex(TABLES + 0x40000 + 15 * 16, 16)
                + " b=" + hex(item, 0x12) + " c=" + hex(item - 0x12, 0x12) + " storage=" + hex(TABLES + 0x60000, 120));
        String late = parts.length > 9 ? parts[9] : "";
        int lateAt = parts.length > 10 ? Integer.parseInt(parts[10]) : -1;
        int mapBytes = 8 * width * height;
        byte[] mapSeen = emu.readMemory(toAddr(MAP), mapBytes).clone();
        byte[] flagsSeen = emu.readMemory(toAddr(TABLES), ITEM_SIZE * 16).clone();
        String rngSeen = "";
        if (wood) {
            println("EMU " + label + " pass=start rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1))
                    + "," + hex4(getWord(STATE + RNG_2)));
            // The transport priorities the flag exchange reads (0x43b054: the player's pointer at +0x64, less 0x55, indexed
            // by the good): the 32 bytes for the goods 0 to 31.
            println("EMU " + label + " prio=" + hex(getInt(STATE + 0x64) - 0x55, 32) + " at=" + Long.toHexString(getInt(STATE + 0x64)));
        }
        String[] puts = parts.length > 11 ? parts[11].split(";") : new String[0];
        String[] sets = parts.length > 12 ? parts[12].split(";") : new String[0];
        byte[] castle = emu.readMemory(toAddr(item - 0x12), 0x12).clone();
        for (int pass = 0; pass < passes; pass++) {
            if (pass == lateAt && !late.isEmpty()) {
                for (String road : late.split(";")) {
                    println("EMU " + label + " late-road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
                }
            }
            for (String text : sets) {
                // An object code written by hand into a node's object byte before a pass (bit 7 of the byte kept): PASS,X,Y,CODE
                // with the code in decimal (a stone heap's code is 72 to 79).
                if (text.startsWith("pw@")) {
                    // A player word written by hand before a pass: pw@PASS,OFFSET,VALUE (the click form w@O,V of the construct verb has another layout), the offset and the value in decimal, as a click
                    // of the distribution panels writes it (the toolmaker's scenarios set the tool weights this way).
                    String[] word = text.substring(3).split(",");
                    if (pass == Integer.parseInt(word[0])) {
                        putWord(player + Integer.parseInt(word[1]), Integer.parseInt(word[2]));
                    }
                    continue;
                }
                if (text.startsWith("rr@")) {
                    // The road click of the remove verb (0x462d88, the take-down 0x462e1d) on a node of a road before a pass:
                    // rr@PASS,X,Y, so a building's flag loses its road to the castle after the knights stand inside.
                    String[] road = text.substring(3).split(",");
                    if (pass == Integer.parseInt(road[0])) {
                        putWord(player + 0xfc, Integer.parseInt(road[1]));
                        putWord(player + 0xfe, Integer.parseInt(road[2]));
                        emu.writeMemory(toAddr(player + 0x100), new byte[4]);
                        runClick(0x462d88L);
                    }
                    continue;
                }
                if (text.startsWith("sj@")) {
                    // The job byte (byte 0, the job times 4) of a settler written by hand before a pass: sj@PASS,SLOT,BYTE in decimal, as
                    // a knight of a higher level stands in the castle (the castle's three knights start at level 0, and no promotion
                    // comes within a scenario's passes).
                    String[] job = text.substring(3).split(",");
                    if (pass == Integer.parseInt(job[0])) {
                        emu.writeMemory(toAddr(TABLES + 0x40000 + 16L * Integer.parseInt(job[1])), new byte[] {(byte) Integer.parseInt(job[2])});
                    }
                    continue;
                }
                if (text.startsWith("bd@")) {
                    // The enemy distance of the building under test (the two low bits of its status byte 5) written by hand before a pass:
                    // bd@PASS,VALUE with the value 0 to 3 in decimal, as the scan 0x45f402 leaves it where another party's land is near
                    // (docs/rules/military-buildings.md, "The enemy distance"). A SET rr@PASS,X,Y runs the road click 0x462d88 on the node X,Y before a pass (a road's take-down). The first knight's entry runs the territory update, whose
                    // rescan writes the bits again, so the value holds until then.
                    String[] distance = text.substring(3).split(",");
                    if (pass == Integer.parseInt(distance[0])) {
                        int status = emu.readMemory(toAddr(item + 5), 1)[0] & 0xfc;
                        emu.writeMemory(toAddr(item + 5), new byte[] {(byte) (status | Integer.parseInt(distance[1]))});
                    }
                    continue;
                }
                if (text.startsWith("k@")) {
                    // A stock word of the castle's storage written by hand before a pass: k@PASS,GOOD,COUNT (the word at +4 + 2 * GOOD of
                    // the storage item, decimal), as the k@G,N click of the remove verb writes it (the castle's scenarios without a sword
                    // and a shield).
                    String[] stockWord = text.substring(2).split(",");
                    if (pass == Integer.parseInt(stockWord[0])) {
                        putWord(TABLES + 0x60000 + 4 + 2L * Integer.parseInt(stockWord[1]), Integer.parseInt(stockWord[2]));
                    }
                    continue;
                }
                if (text.startsWith("lw@")) {
                    // A list word of the castle's storage written by hand before a pass: lw@PASS,JOB,VALUE (the word at +0x42 + 2 * JOB of the
                    // storage item, decimal), as a castle that holds no waiting settler of the job has it with the value 0
                    // (docs/rules/storehouse.md, "The searches").
                    String[] listWord = text.substring(3).split(",");
                    if (pass == Integer.parseInt(listWord[0])) {
                        putWord(TABLES + 0x60000 + 0x42 + 2L * Integer.parseInt(listWord[1]), Integer.parseInt(listWord[2]));
                    }
                    continue;
                }
                if (text.startsWith("ld@")) {
                    // Lake details written by hand into a rectangle of nodes before a pass: ld@PASS,X0,Y0,X1,Y1,VALUE (corners
                    // included, the value in decimal), as the fisher's scenario of a lake with no fish has them. The byte is the
                    // link of a flag or building node, so the rectangle must hold none.
                    String[] lake = text.substring(3).split(",");
                    if (pass != Integer.parseInt(lake[0])) {
                        continue;
                    }
                    for (int ly = Integer.parseInt(lake[2]); ly <= Integer.parseInt(lake[4]); ly++) {
                        for (int lx = Integer.parseInt(lake[1]); lx <= Integer.parseInt(lake[3]); lx++) {
                            long detail = layerA + layerB + ((((long) ly << bits) + lx) * 4);
                            emu.writeMemory(toAddr(detail), new byte[] {(byte) Integer.parseInt(lake[5])});
                        }
                    }
                    continue;
                }
                String[] set = text.split(",");
                if (pass != Integer.parseInt(set[0])) {
                    continue;
                }
                long at = layerA + (((long) Integer.parseInt(set[2]) << bits) + Integer.parseInt(set[1])) * 4 + 3;
                int old = emu.readMemory(toAddr(at), 1)[0] & 0x80;
                emu.writeMemory(toAddr(at), new byte[] {(byte) (old | Integer.parseInt(set[3]))});
            }
            for (String text : puts) {
                if (text.isEmpty()) {
                    continue;
                }
                // A good laid on a flag by hand, as the put of 0x436b46 lays it: the good on a place, the place's
                // destination word cleared, and bit 7 of the flag's byte 4 set (the woodcutter's own put is not waited
                // for). The put is PASS,PLACE,GOOD for the hut's flag, or PASS,PLACE,GOOD,SLOT for the flag of that slot.
                String[] put = text.split(",");
                if (pass != Integer.parseInt(put[0])) {
                    continue;
                }
                long target = put.length > 3 ? TABLES + (long) ITEM_SIZE * Integer.parseInt(put[3]) : flag;
                int place = Integer.parseInt(put[1]);
                emu.writeMemory(toAddr(target + 0xc + place), new byte[] {(byte) Integer.parseInt(put[2])});
                putWord(target + 0x14 + 2 * place, 0);
                emu.writeMemory(toAddr(target + 4), new byte[] {(byte) (emu.readMemory(toAddr(target + 4), 1)[0] | 0x80)});
            }
            switchSetting(pass);
            clock += 8;
            int phase = simulationPass(clock);
            afterPass(pass, clock);
            StringBuilder line = new StringBuilder();
            if (wood) {
                byte[] mapNow = emu.readMemory(toAddr(MAP), mapBytes);
                StringBuilder objects = new StringBuilder();
                for (int ty = 0; ty < height; ty++) {
                    for (int tx = 0; tx < width; tx++) {
                        int at = ty * 8 * width + tx * 4 + 3;
                        if (mapNow[at] != mapSeen[at]) {
                            objects.append(objects.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                                    .append(String.format("%02X>%02X", mapSeen[at] & 0xff, mapNow[at] & 0xff));
                        }
                    }
                }
                if (objects.length() > 0) {
                    line.append(" o=").append(objects);
                }
                // fl= lists the nodes whose flag byte (byte 0 of record A) changed, as o= lists the object bytes.
                StringBuilder flagBytes = new StringBuilder();
                for (int ty = 0; ty < height; ty++) {
                    for (int tx = 0; tx < width; tx++) {
                        int at = ty * 8 * width + tx * 4;
                        if (mapNow[at] != mapSeen[at]) {
                            flagBytes.append(flagBytes.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                                    .append(String.format("%02X>%02X", mapSeen[at] & 0xff, mapNow[at] & 0xff));
                        }
                    }
                }
                if (flagBytes.length() > 0) {
                    line.append(" fl=").append(flagBytes);
                }
                // ld= lists the nodes whose byte 0 of record B (the lake detail of a lake's middle, docs/rules/fishing.md) changed.
                StringBuilder lakeBytes = new StringBuilder();
                for (int ty = 0; ty < height; ty++) {
                    for (int tx = 0; tx < width; tx++) {
                        int at = ty * 8 * width + (width + tx) * 4;
                        if (mapNow[at] != mapSeen[at]) {
                            lakeBytes.append(lakeBytes.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                                    .append(String.format("%02X>%02X", mapSeen[at] & 0xff, mapNow[at] & 0xff));
                        }
                    }
                }
                if (lakeBytes.length() > 0) {
                    line.append(" ld=").append(lakeBytes);
                }
                mapSeen = mapNow.clone();
                byte[] flagsNow = emu.readMemory(toAddr(TABLES), ITEM_SIZE * 16);
                for (int f = 0; f < 16; f++) {
                    if (!java.util.Arrays.equals(java.util.Arrays.copyOfRange(flagsNow, ITEM_SIZE * f, ITEM_SIZE * f + ITEM_SIZE),
                            java.util.Arrays.copyOfRange(flagsSeen, ITEM_SIZE * f, ITEM_SIZE * f + ITEM_SIZE))) {
                        line.append(" f").append(f).append("=").append(hex(TABLES + (long) ITEM_SIZE * f, ITEM_SIZE));
                    }
                }
                flagsSeen = flagsNow.clone();
                String rngNow = hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + ","
                        + hex4(getWord(STATE + RNG_2));
                if (!rngNow.equals(rngSeen)) {
                    line.append(" rng=").append(rngNow);
                    rngSeen = rngNow;
                }
            }
            byte[] now = emu.readMemory(toAddr(TABLES + 0x40000), 16 * 64);
            for (int s = 0; s < 64; s++) {
                boolean changed = false;
                for (int i = 0; i < 16; i++) {
                    changed |= now[16 * s + i] != settlers[16 * s + i];
                }
                if (changed) {
                    StringBuilder h = new StringBuilder();
                    for (int i = 0; i < 16; i++) {
                        h.append(String.format("%02X", now[16 * s + i] & 0xff));
                    }
                    line.append(" s").append(s).append("=").append(h);
                }
            }
            settlers = now.clone();
            byte[] bnow = emu.readMemory(toAddr(item), 0x12);
            if (!java.util.Arrays.equals(bnow, building)) {
                line.append(" b=").append(hex(item, 0x12));
                building = bnow.clone();
            }
            byte[] cnow = emu.readMemory(toAddr(item - 0x12), 0x12);
            if (!java.util.Arrays.equals(cnow, castle)) {
                line.append(" c=").append(hex(item - 0x12, 0x12));
                castle = cnow.clone();
            }
            byte[] snow = emu.readMemory(toAddr(TABLES + 0x60000), 120);
            if (!java.util.Arrays.equals(snow, storage)) {
                line.append(" st=").append(hex(TABLES + 0x60000, 120));
                storage = snow.clone();
            }
            // it<k>= the 120 bytes of the storage item in slot k (a storehouse's, from slot 1 on) where they changed since the pass before, the
            // items of the player's other storages that the scenario setting stores stands (the castle's is st=).
            for (int k = 1; k < getWord(STATE + 0x266); k++) {
                String itemNow = hex(TABLES + 0x60000 + 120L * k, 120);
                if (!itemNow.equals(otherItems.put(k, itemNow))) {
                    line.append(" it").append(k).append("=").append(itemNow);
                }
            }
            // cd= the word +0x160 of the player's block (the countdown of the storage tail's request for a settler without a job) where it changed.
            String countdownNow = Integer.toString(getWord(player + 0x160));
            if (!countdownNow.equals(otherItems.put(-1, countdownNow))) {
                line.append(" cd=").append(countdownNow);
            }
            if (type == STOREHOUSE) {
                // sh= the storehouse's own storage item once its handler allocated it (0x42ecc7), and sl= the storage table's words +0x266 (slots in
                // use) and +0x264 (the limit) where they changed: a full table lets the handler allocate none.
                String shNow = (emu.readMemory(toAddr(item + 5), 1)[0] & 0x10) != 0 ? hex(getInt(item + 0xe), 0x78) : "";
                if (!shNow.equals(storeSeen)) {
                    line.append(" sh=").append(shNow.isEmpty() ? "-" : shNow);
                    storeSeen = shNow;
                }
                String slNow = getWord(STATE + 0x266) + "/" + getWord(STATE + 0x264);
                if (!slNow.equals(slotsSeen)) {
                    line.append(" sl=").append(slNow);
                    slotsSeen = slNow;
                }
            }
            if (isMilitary(type)) {
                // own= the nodes the player owns (word +0x112 of the player block) where the count moved: the territory update a knight's entry runs.
                String ownNow = Long.toHexString(getInt(getInt(STATE + 0x64) + 0x112));
                if (!ownNow.equals(ownSeen)) {
                    line.append(" own=").append(ownNow);
                    ownSeen = ownNow;
                }
            }
            markSeen = appendMarks(line, markSeen);
            println("EMU " + label + " pass=" + pass + " phase=" + phase + " clock=" + clock + line);
        }
    }

    /** The routines a click may reach that need no emulation: the sound request and the error message of a refusal. */
    private static final long[] CLICK_SKIPS = {0x44fd5fL, 0x44c768L};

    /**
     * Runs a click routine (0x4615cf, 0x462d88) to its return, skipping the calls of the sound request and of the error
     * message as a ret does. Returns the sound the first request asked for, or -1 where none was asked.
     */
    private int runClick(long entry) throws Exception {
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        emu.writeRegister(emu.getPCRegister(), entry);
        emu.setBreakpoint(toAddr(RETURN));
        for (long skip : CLICK_SKIPS) {
            emu.setBreakpoint(toAddr(skip));
        }
        int first = -1;
        try {
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    break;
                }
                if (pc == 0x44fd5fL && first < 0) {
                    first = emu.readMemory(toAddr(REGISTERS), 1)[0] & 0xff;
                }
                long sp = emu.readRegister("ESP").longValue();
                emu.writeRegister("ESP", sp + 4);
                emu.writeRegister(emu.getPCRegister(), getInt(sp));
            }
        } finally {
            emu.clearBreakpoint(toAddr(RETURN));
            for (long skip : CLICK_SKIPS) {
                emu.clearBreakpoint(toAddr(skip));
            }
        }
        emu.writeRegister("ESP", esp + 4);
        return first;
    }

    /** What the removal lines compare: the map, the item tables, the counts, and the generator. */
    private static final class Snapshot {
        byte[] map;
        byte[] settlers;
        byte[] flags;
        byte[] buildings;
        byte[] storage;
        byte[] stores;
        String counts;
        String rng;
        String own;
        String messages;
        String playerBytes;
        String gold;
    }

    /** The gm= words of players 0 and 1 (see reportGold). */
    private String goldWords() throws Exception {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < 2; i++) {
            long block = PLAYERS + 0x1000 + 0x2000L * i;
            text.append(i == 0 ? "" : ";").append(i).append(":")
                    .append(Long.toHexString(getInt(block + 0x17c))).append(",")
                    .append(Long.toHexString(getInt(block + 0x178))).append(",")
                    .append(Long.toHexString(getInt(block + 0x180))).append(",")
                    .append(Integer.toHexString(getWord(block + 0x184))).append(",")
                    .append(Integer.toHexString(getWord(block + 0x186))).append(",")
                    .append(Integer.toHexString(getWord(block + 0x188))).append(",")
                    .append(Long.toHexString(getInt(block + 0x11a)));
            for (int level = 0; level < 5; level++) {
                text.append(",").append(Integer.toHexString(getWord(block - 0xe + 2L * level)));
            }
        }
        return text.toString();
    }

    /**
     * morale:G,C,T,K,A,W,O1,O2,O3 (hexadecimal words) runs the player routine 0x42b1ce alone for player 0, on a state with the
     * accumulators +0x17c = G and +0x180 = C, the total of resource 1 (+0x4c) T, the word +0x5a K, the word +0x15e A, the knight
     * strength +0x11a = W, and the other players' +0x11a = O1, O2, and O3. It prints the results +0x184 (morale), +0x186 (strength
     * ratio), and +0x188 (gold total), and the three accumulators, which the routine clears. A word +0x178 of 0x77 shows the clear.
     */
    private void morale(String rest) throws Exception {
        String[] f = rest.split(",");
        prepare();
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        zero(PLAYERS, 0xa000);
        long p0 = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, p0);
        putInt(p0 + 0x17c, Long.parseLong(f[0], 16));
        putInt(p0 + 0x180, Long.parseLong(f[1], 16));
        putInt(STATE + 0x4c, Long.parseLong(f[2], 16));
        putWord(STATE + 0x5a, Integer.parseInt(f[3], 16));
        putWord(p0 + 0x15e, Integer.parseInt(f[4], 16));
        putInt(p0 + 0x178, 0x77);
        putInt(p0 + 0x11a, Long.parseLong(f[5], 16));
        for (int i = 0; i < 3; i++) {
            putInt(PLAYERS + 0x3000 + 0x2000L * i + 0x11a, Long.parseLong(f[6 + i], 16));
        }
        call(0x42b1ce);
        println("EMU morale morale=" + Integer.toHexString(getWord(p0 + 0x184)) + " strength="
                + Integer.toHexString(getWord(p0 + 0x186)) + " total=" + Integer.toHexString(getWord(p0 + 0x188))
                + " acc=" + Long.toHexString(getInt(p0 + 0x17c)) + "," + Long.toHexString(getInt(p0 + 0x178)) + ","
                + Long.toHexString(getInt(p0 + 0x180)));
    }

    /**
     * phase:P:COUNT:S0,S1,S2:B0;B1;B2;B3 (hexadecimal words) runs the routine the phase table at 0x4292ee gives phase P (33 to 48: the
     * routine of player (P - 33) mod 4, 0x4293f6, 0x42944d, 0x4294a4, or 0x4294fb) on a state whose phase word +0x26c is P, whose phase count
     * +0x286 is COUNT, and whose generator words are S0 to S2. A block Bn is FLAGS/THRESHOLD: its byte 2 and its word +0x1ae. The executor's
     * entry 0x46986d stops the run (the call is recorded, its routine is slice 03's). It prints the phase word after the run, the player
     * whose executor entry was called, and the generator's words.
     */
    private void phase(String rest) throws Exception {
        String[] f = rest.split(":");
        int phase = Integer.parseInt(f[0], 16);
        int count = Integer.parseInt(f[1], 16);
        int[] rng = words(f[2]);
        String[] blocks = f[3].split(";");
        prepare();
        zero(PLAYERS, 0xa000);
        long[] block = new long[4];
        for (int p = 0; p < 4; p++) {
            block[p] = PLAYERS + 0x1000 + 0x2000L * p;
            putInt(STATE + 0x64 + 4L * p, block[p]);
            String[] b = blocks[p].split("/");
            emu.writeMemory(toAddr(block[p] + 2), new byte[] {(byte) Integer.parseInt(b[0], 16)});
            putWord(block[p] + 0x1ae, Integer.parseInt(b[1], 16));
        }
        putWord(STATE + 0x26c, phase);
        putWord(STATE + 0x286, count);
        putWord(STATE + RNG_0, rng[0]);
        putWord(STATE + RNG_1, rng[1]);
        putWord(STATE + RNG_2, rng[2]);
        long[] routines = {0x4293f6, 0x42944d, 0x4294a4, 0x4294fb};
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        long stop = runTo(routines[(phase - 33) % 4], RETURN, 0x46986d);
        String exec = "-";
        if (stop == 0x46986d) {
            long at = getInt(REGISTERS + 0x30);
            for (int p = 0; p < 4; p++) {
                if (block[p] == at) {
                    exec = Integer.toString(p);
                }
            }
        }
        println("EMU phase in=" + rest.toUpperCase() + " end=" + Integer.toHexString(getWord(STATE + 0x26c)) + " exec=" + exec
                + " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2)));
    }

    /**
     * character:C (decimal) runs 0x420ba0, the routine the player setup calls for a character from 1 to 11, with the character in the word
     * [EDI+8] and the player block in [EDI+0x30]. It prints the six words the routine stores at +0x18e to +0x198, in hexadecimal.
     */
    private void character(String rest) throws Exception {
        prepare();
        zero(PLAYERS, 0xa000);
        long block = PLAYERS + 0x1000;
        putInt(REGISTERS + 0x30, block);
        putWord(REGISTERS + 8, Integer.parseInt(rest));
        call(0x420ba0);
        StringBuilder words = new StringBuilder();
        for (int i = 0; i < 6; i++) {
            words.append(i == 0 ? "" : ",").append(Integer.toHexString(getWord(block + 0x18e + 2L * i)));
        }
        println("EMU character in=" + rest + " words=" + words);
    }

    /**
     * settings:RNG:BLOCK:BUILDINGS:SETTLERS:STORAGES (hexadecimal) runs the military half 0x46cf43 of the settings task for player 1, with the
     * its call of the recruiting routine 0x447770 recorded (n=, the count it asks for) and skipped. RNG the three generator words; BLOCK is
     * BYTE2/W18E,W196/COUNTS/KNIGHTS/WAITING/UNTYPED/NEW (BYTE2 the byte 2; the character words +0x18e and +0x196; COUNTS the words +0x1b0 and +0x170;
     * KNIGHTS the words -0xe to -6; WAITING the 27 words +0x366; UNTYPED the words +0x18, +0x2c, +0x2e; NEW the words -0x10 and the dword +0x11a);
     * BUILDINGS and SETTLERS as the verb census; STORAGES are SLOT=OWNER-SWORDS,SHIELDS,JOBLESS,HEAD (the item's owner byte and the words
     * +0x36, +0x38, +0x40, +0x6c). It prints the block's results (r=: byte 2, +0x170, +0x1b0, +0x18a, +0x1aa, +0x1ac, the bytes -4 to -1, the words
     * -0x10 and -0xe, the dword +0x11a), the generator after the run (g=), each settler's first byte (s=), and each storage's four words (m=).
     */
    private void settings(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        zero(MINI_BITMAPS, 0x1000);
        zero(MINI_SCRATCH, 0x100);
        int[] rng = hexList(f[0], 3);
        for (int i = 0; i < 3; i++) {
            putWord(STATE + RNG_0 + 2L * i, rng[i]);
        }
        long block = miniBlock(1);
        String[] b = f[1].split("/", -1);
        emu.writeMemory(toAddr(block + 2), new byte[] {(byte) hexList(b[0], 1)[0]});
        int[] chars = hexList(b[1], 2);
        putWord(block + 0x18e, chars[0]);
        putWord(block + 0x196, chars[1]);
        int[] counts = hexList(b[2], 2);
        putWord(block + 0x1b0, counts[0]);
        putWord(block + 0x170, counts[1]);
        int[] knights = hexList(b[3], 5);
        for (int i = 0; i < 5; i++) {
            putWord(block - 0xe + 2L * i, knights[i]);
        }
        int[] waiting = hexList(b[4], 27);
        for (int i = 0; i < 27; i++) {
            putWord(block + 0x366 + 2L * i, waiting[i]);
        }
        int[] untyped = hexList(b[5], 3);
        putWord(block + 0x18, untyped[0]);
        putWord(block + 0x2c, untyped[1]);
        putWord(block + 0x2e, untyped[2]);
        int[] made = hexList(b[6], 3);
        putWord(block - 0x10, made[0]);
        putInt(block + 0x11a, ((long) made[2] << 16) | made[1]);
        miniBuildings(f[2]);
        putInt(STATE + 0xa8, MINI_BITMAPS);
        putWord(STATE + 0x260, markSlots(f[2], MINI_BITMAPS));
        putInt(STATE + 0xa0, MINI_SETTLER);
        putInt(STATE + 0xac, MINI_BITMAPS + 0x100);
        if (!f[3].isEmpty() && !f[3].equals("-")) {
            for (String item : f[3].split(";")) {
                String[] p = item.split("=");
                byte[] bytes = new byte[16];
                for (int i = 0; i < 16; i++) {
                    bytes[i] = (byte) Integer.parseInt(p[1].substring(2 * i, 2 * i + 2), 16);
                }
                emu.writeMemory(toAddr(MINI_SETTLER + 16L * Integer.parseInt(p[0], 16)), bytes);
            }
        }
        putWord(STATE + 0x262, markSlots(f[3], MINI_BITMAPS + 0x100));
        putInt(STATE + 0xf4, MINI_BITMAPS + 0x200);
        if (!f[4].isEmpty() && !f[4].equals("-")) {
            for (String item : f[4].split(";")) {
                String[] p = item.split("=");
                long at = MINI_STORAGES + 0x78L * Integer.parseInt(p[0], 16);
                String[] w = p[1].split("-");
                emu.writeMemory(toAddr(at), new byte[] {(byte) Integer.parseInt(w[0], 16)});
                int[] v = hexList(w[1], 4);
                putWord(at + 0x36, v[0]);
                putWord(at + 0x38, v[1]);
                putWord(at + 0x40, v[2]);
                putWord(at + 0x6c, v[3]);
            }
        }
        putWord(STATE + 0x266, markSlots(f[4], MINI_BITMAPS + 0x200));
        putInt(STATE + 0xbc, MINI_SCRATCH);
        standMiniStores();
        putInt(REGISTERS + 0x30, block);
        String[] recruit = {"-"};
        runHooked(0x46cf43, pc -> {
            try {
                recruit[0] = Integer.toHexString(getWord(REGISTERS + 0x10));
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x447770);
        StringBuilder out = new StringBuilder("EMU settings in=" + rest.toUpperCase() + " n=" + recruit[0] + " r=");
        out.append(hex(block + 2, 1)).append(",").append(Integer.toHexString(getWord(block + 0x170))).append(",")
                .append(Integer.toHexString(getWord(block + 0x1b0))).append(",").append(Integer.toHexString(getWord(block + 0x18a))).append(",")
                .append(Integer.toHexString(getWord(block + 0x1aa))).append(",").append(Integer.toHexString(getWord(block + 0x1ac))).append(",")
                .append(hex(block - 4, 4)).append(",").append(Integer.toHexString(getWord(block - 0x10))).append(",")
                .append(Integer.toHexString(getWord(block - 0xe))).append(",").append(Long.toHexString(getInt(block + 0x11a)));
        out.append(" g=").append(wordsAt(STATE + RNG_0, 3)).append(" s=");
        if (!f[3].isEmpty() && !f[3].equals("-")) {
            String sep = "";
            for (String item : f[3].split(";")) {
                int slot = Integer.parseInt(item.split("=")[0], 16);
                out.append(sep).append(Integer.toHexString(slot)).append(":").append(hex(MINI_SETTLER + 16L * slot, 1));
                sep = ",";
            }
        } else {
            out.append("-");
        }
        out.append(" m=");
        if (!f[4].isEmpty() && !f[4].equals("-")) {
            String sep = "";
            for (String item : f[4].split(";")) {
                int slot = Integer.parseInt(item.split("=")[0], 16);
                long at = MINI_STORAGES + 0x78L * slot;
                out.append(sep).append(Integer.toHexString(slot)).append(":").append(Integer.toHexString(getWord(at + 0x36))).append("/")
                        .append(Integer.toHexString(getWord(at + 0x38))).append("/").append(Integer.toHexString(getWord(at + 0x40))).append("/")
                        .append(Integer.toHexString(getWord(at + 0x6c)));
                sep = ",";
            }
        } else {
            out.append("-");
        }
        println(out.toString());
    }

    /**
     * recruit:COUNT:SETTLERS:STORAGES (hexadecimal) runs the recruiting routine 0x447770 (the panel's make-knights buttons of 1, 5, 20, and 100
     * and the settings task) for player 1 with the count COUNT in the frame's word +0x10. SETTLERS are SLOT=32 digits (16 bytes) and STORAGES
     * SLOT=OWNER-SWORDS,SHIELDS,JOBLESS,HEAD as the verb settings. It prints the knights made (n=), the player's words -0x10 and -0xe and the dword
     * +0x11a (p=), the first byte of each settler (s=), and each storage's four words (m=).
     */
    private void recruit(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        zero(MINI_BITMAPS, 0x1000);
        long block = miniBlock(1);
        putWord(block - 0x10, 0x40);
        putInt(STATE + 0xa8, MINI_BITMAPS);
        putInt(STATE + 0xa0, MINI_SETTLER);
        putInt(STATE + 0xac, MINI_BITMAPS + 0x100);
        for (String item : f[1].equals("-") ? new String[0] : f[1].split(";")) {
            String[] p = item.split("=");
            byte[] bytes = new byte[16];
            for (int i = 0; i < 16; i++) {
                bytes[i] = (byte) Integer.parseInt(p[1].substring(2 * i, 2 * i + 2), 16);
            }
            emu.writeMemory(toAddr(MINI_SETTLER + 16L * Integer.parseInt(p[0], 16)), bytes);
        }
        putWord(STATE + 0x262, markSlots(f[1], MINI_BITMAPS + 0x100));
        putInt(STATE + 0xf4, MINI_BITMAPS + 0x200);
        for (String item : f[2].equals("-") ? new String[0] : f[2].split(";")) {
            String[] p = item.split("=");
            long at = MINI_STORAGES + 0x78L * Integer.parseInt(p[0], 16);
            String[] w = p[1].split("-");
            emu.writeMemory(toAddr(at), new byte[] {(byte) Integer.parseInt(w[0], 16)});
            int[] v = hexList(w[1], 4);
            putWord(at + 0x36, v[0]);
            putWord(at + 0x38, v[1]);
            putWord(at + 0x40, v[2]);
            putWord(at + 0x6c, v[3]);
        }
        putWord(STATE + 0x266, markSlots(f[2], MINI_BITMAPS + 0x200));
        standMiniStores();
        putInt(REGISTERS + 0x30, block);
        putInt(REGISTERS + 0x10, Long.parseLong(f[0], 16));
        call(0x447770);
        StringBuilder out = new StringBuilder("EMU recruit in=" + rest.toUpperCase() + " n=" + Integer.toHexString(getWord(REGISTERS + 0x14)));
        out.append(" p=").append(Integer.toHexString(getWord(block - 0x10))).append(",").append(Integer.toHexString(getWord(block - 0xe)))
                .append(",").append(Long.toHexString(getInt(block + 0x11a))).append(" s=");
        String sep = "";
        for (String item : f[1].equals("-") ? new String[0] : f[1].split(";")) {
            int slot = Integer.parseInt(item.split("=")[0], 16);
            out.append(sep).append(Integer.toHexString(slot)).append(":").append(hex(MINI_SETTLER + 16L * slot, 1));
            sep = ",";
        }
        out.append(" m=");
        sep = "";
        for (String item : f[2].equals("-") ? new String[0] : f[2].split(";")) {
            int slot = Integer.parseInt(item.split("=")[0], 16);
            long at = MINI_STORAGES + 0x78L * slot;
            out.append(sep).append(Integer.toHexString(slot)).append(":").append(Integer.toHexString(getWord(at + 0x36))).append("/")
                    .append(Integer.toHexString(getWord(at + 0x38))).append("/").append(Integer.toHexString(getWord(at + 0x40))).append("/")
                    .append(Integer.toHexString(getWord(at + 0x6c)));
            sep = ",";
        }
        println(out.toString());
    }

    /** distribute:OWNED:FRONT:STOCK (hexadecimal) runs 0x473795 for player 1's block; see the header. */
    private void distribute(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        long block = miniBlock(1);
        putInt(block + 0x112, Long.parseLong(f[0], 16));
        emu.writeMemory(toAddr(block - 1), new byte[] {(byte) Integer.parseInt(f[1], 16)});
        int[] stock = hexList(f[2], 26);
        for (int e = 0; e < 26; e++) {
            putWord(block + 0x39c + 2L * e, stock[e]);
        }
        standMiniStores();
        putInt(REGISTERS + 0x30, block);
        call(0x473795);
        println("EMU distribute in=" + rest.toUpperCase() + " t=" + wordsAt(block - 0x80, 9) + " r=" + wordsAt(block + 0x140, 14));
    }

    // The mini world of the emergency program verbs: four player blocks, the building table, the flag table, the storage table, and a
    // 32 by 32 map of links, in memory the other verbs leave alone.
    private static final long MINI_BUILDINGS = 0x27000000L;
    private static final long MINI_FLAGS = 0x27100000L;
    private static final long MINI_STORAGES = 0x27200000L;
    private static final long MINI_MAP = 0x27300000L;
    private static final long MINI_SETTLER = 0x27400000L;

    private static long miniBlock(int player) {
        return PLAYERS + 0x1000 + 0x2000L * player;
    }

    private static int[] hexList(String list, int count) {
        int[] values = new int[count];
        String[] parts = list == null || list.isEmpty() ? new String[0] : list.split(",");
        for (int i = 0; i < count && i < parts.length; i++) {
            values[i] = Integer.parseInt(parts[i], 16);
        }
        return values;
    }

    /**
     * Builds the mini world from four player blocks written BYTE2/FLAGS/OWED/SLOTS/TIMER/STOCK/SET/COUNT (every field optional,
     * hexadecimal, a list written with commas): BYTE2 the block's byte 2; FLAGS its byte +0x163; OWED the bytes +0x164 and +0x165; SLOTS the
     * words +0x166, +0x168, and +0x16a; TIMER the word +0x16c; STOCK the planks and the stones of the player's storage item (the words
     * +0x14 and +0x18); SET the words +0x148, +0x14a, +0x14c, and +0x14e; COUNT the words +0x1b0, +0x1b2, and +0x170. Player p's storage is
     * item p of the storage table.
     */
    private void miniWorld(String blocks) throws Exception {
        prepare();
        zero(PLAYERS, 0xa000);
        zero(MINI_BUILDINGS, 0x2000);
        zero(MINI_FLAGS, 0x2000);
        zero(MINI_STORAGES, 0x1000);
        zero(MINI_MAP, 0x4000);
        zero(MINI_SETTLER, 0x100);
        putInt(STATE + 0x98, MINI_FLAGS);
        putInt(STATE + 0x9c, MINI_BUILDINGS);
        putInt(STATE + 0xf0, MINI_STORAGES);
        putInt(STATE + 0x24, MINI_MAP);
        putWord(STATE + 0x1c2, 32);
        putWord(STATE + 0x1c4, 32);
        call(0x42195c);
        String[] list = blocks.split(";");
        for (int p = 0; p < 4; p++) {
            long block = miniBlock(p);
            putInt(STATE + 0x64 + 4L * p, block);
            putWord(block, p);
            putWord(block + 0x108, p);
            String[] f = (p < list.length ? list[p] : "").split("/", -1);
            emu.writeMemory(toAddr(block + 2), new byte[] {(byte) hexList(f.length > 0 ? f[0] : "", 1)[0]});
            emu.writeMemory(toAddr(block + 0x163), new byte[] {(byte) hexList(f.length > 1 ? f[1] : "", 1)[0]});
            int[] owed = hexList(f.length > 2 ? f[2] : "", 2);
            emu.writeMemory(toAddr(block + 0x164), new byte[] {(byte) owed[0], (byte) owed[1]});
            int[] slots = hexList(f.length > 3 ? f[3] : "", 3);
            for (int i = 0; i < 3; i++) {
                putWord(block + 0x166 + 2L * i, slots[i]);
            }
            putWord(block + 0x16c, hexList(f.length > 4 ? f[4] : "", 1)[0]);
            int[] stock = hexList(f.length > 5 ? f[5] : "", 2);
            putWord(MINI_STORAGES + 0x78L * p + 0x14, stock[0]);
            putWord(MINI_STORAGES + 0x78L * p + 0x18, stock[1]);
            int[] set = hexList(f.length > 6 ? f[6] : "", 4);
            for (int i = 0; i < 4; i++) {
                putWord(block + 0x148 + 2L * i, set[i]);
            }
            int[] count = hexList(f.length > 7 ? f[7] : "", 3);
            putWord(block + 0x1b0, count[0]);
            putWord(block + 0x1b2, count[1]);
            putWord(block + 0x170, count[2]);
        }
    }

    private String miniBlockLine(int p) throws Exception {
        long block = miniBlock(p);
        return hex(block + 2, 1) + "/" + hex(block + 0x163, 1) + "/" + hex(block + 0x164, 1) + "," + hex(block + 0x165, 1) + "/"
                + Integer.toHexString(getWord(block + 0x166)) + "," + Integer.toHexString(getWord(block + 0x168)) + ","
                + Integer.toHexString(getWord(block + 0x16a)) + "/" + Integer.toHexString(getWord(block + 0x16c)) + "/"
                + Integer.toHexString(getWord(MINI_STORAGES + 0x78L * p + 0x14)) + ","
                + Integer.toHexString(getWord(MINI_STORAGES + 0x78L * p + 0x18)) + "//"
                + Integer.toHexString(getWord(block + 0x1b0)) + "," + Integer.toHexString(getWord(block + 0x1b2)) + ","
                + Integer.toHexString(getWord(block + 0x170));
    }

    private String miniBlocks() throws Exception {
        StringBuilder out = new StringBuilder();
        for (int p = 0; p < 4; p++) {
            out.append(p == 0 ? "" : ";").append(miniBlockLine(p));
        }
        return out.toString();
    }

    /** Writes the building items of SLOT=36 hexadecimal digits;... (18 bytes each) at their slots of the building table. */
    private void miniBuildings(String list) throws Exception {
        if (list == null || list.isEmpty() || list.equals("-")) {
            return;
        }
        for (String item : list.split(";")) {
            String[] parts = item.split("=");
            long at = MINI_BUILDINGS + 0x12L * Integer.parseInt(parts[0], 16);
            byte[] bytes = new byte[0x12];
            for (int i = 0; i < 0x12 && 2 * i + 1 < parts[1].length(); i++) {
                bytes[i] = (byte) Integer.parseInt(parts[1].substring(2 * i, 2 * i + 2), 16);
            }
            emu.writeMemory(toAddr(at), bytes);
        }
    }

    private String miniBuilding(int slot) throws Exception {
        return hex(MINI_BUILDINGS + 0x12L * slot, 0x12);
    }

    /**
     * Runs the routine at the entry to its return, with the calls to the addresses in hooks recorded and skipped: at a hook the callback
     * runs and the routine returns at once to its caller, as a call that did nothing would.
     */
    private void runHooked(long entry, java.util.function.LongConsumer onHook, long... hooks) throws Exception {
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        long[] stops = new long[hooks.length + 1];
        stops[0] = RETURN;
        System.arraycopy(hooks, 0, stops, 1, hooks.length);
        long pc = entry;
        while (true) {
            long stop = runTo(pc, stops);
            if (stop == RETURN) {
                return;
            }
            onHook.accept(stop);
            long sp = emu.readRegister("ESP").longValue();
            pc = getInt(sp);
            emu.writeRegister("ESP", sp + 4);
            if (pc == RETURN) {
                // A hook reached by a jump (a tail call) returns to the caller of the routine.
                return;
            }
        }
    }

    /**
     * warn:BLOCKS[:BUILDINGS] (hexadecimal; the blocks as miniWorld, the buildings as miniBuildings) runs the player check 0x42abac for the four
     * blocks: Player_CheckWarnings (0x42abed) for each in player order, with the call to the message routine Msg_Post (0x431c31) recorded and
     * skipped. It prints the blocks after the run as BYTE2/FLAGS/OWED/SLOTS/TIMER/STOCK//COUNT, the messages posted as CODE@PLAYER, and the
     * building items.
     */
    private void warn(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld(f[0]);
        miniBuildings(f.length > 1 ? f[1] : "-");
        standMiniStores();
        java.util.List<String> posted = new java.util.ArrayList<>();
        runHooked(0x42abac, pc -> {
            try {
                posted.add(Integer.toHexString(getWord(REGISTERS)) + "@" + getWord(REGISTERS + 8));
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x431c31);
        println("EMU warn in=" + rest.toUpperCase() + " blocks=" + miniBlocks() + " msgs=" + (posted.isEmpty() ? "-" : String.join(",", posted)));
    }

    /**
     * sitepass:E:BLOCKS:SLOT:BUILDING:FLAG:RNG[:fail] (hexadecimal) runs the building pass's turn of the building site in the slot SLOT of the
     * building table (the item BUILDING, 36 digits) for the entry E: p the site's turn 0x42d55f, which asks for the builder, keeps the two ranks,
     * and takes a site down (0x4617fd), or d the digger's request from 0x42d4a3 on, for a large site that is not levelled. The building's flag is
     * flag slot 1, whose request bytes +0x42 to +0x45 are FLAG (8 digits). RNG are the generator's words. The worker request 0x42be63 and the
     * take-down 0x4617fd are recorded and skipped; with fail the request fails (the sign flag is set). It prints the building item, the flag's
     * bytes +0x42 to +0x45, the request as JOB/TOOL, the take-down as X,Y, and the generator's words.
     */
    private void sitepass(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld(f[1]);
        int slot = Integer.parseInt(f[2], 16);
        miniBuildings(slot + "=" + f[3]);
        putWord(MINI_BUILDINGS + 0x12L * slot + 6, 1);
        long flagItem = MINI_FLAGS + 0x46L;
        for (int i = 0; i < 4; i++) {
            emu.writeMemory(toAddr(flagItem + 0x42 + i), new byte[] {(byte) Integer.parseInt(f[4].substring(2 * i, 2 * i + 2), 16)});
        }
        int[] rng = words(f[5]);
        putWord(STATE + RNG_0, rng[0]);
        putWord(STATE + RNG_1, rng[1]);
        putWord(STATE + RNG_2, rng[2]);
        boolean fail = f.length > 6 && f[6].equals("fail");
        putInt(REGISTERS + 0x24, MINI_BUILDINGS + 0x12L * slot);
        putWord(REGISTERS + 8, slot);
        java.util.List<String> calls = new java.util.ArrayList<>();
        runHooked(f[0].equals("d") ? 0x42d4a3 : 0x42d55f, pc -> {
            try {
                if (pc == 0x42be63) {
                    calls.add("req=" + Integer.toHexString((int) getInt(REGISTERS)) + "/" + Integer.toHexString((int) getInt(REGISTERS + 0x18)));
                    emu.writeRegister("SF", fail ? 1 : 0);
                } else {
                    calls.add("rm=" + Integer.toHexString(getWord(REGISTERS)) + "," + Integer.toHexString(getWord(REGISTERS + 4)));
                }
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x42be63, 0x4617fd);
        println("EMU sitepass in=" + rest.toUpperCase() + " bld=" + miniBuilding(slot) + " flag=" + hex(flagItem + 0x42, 4) + " calls="
                + (calls.isEmpty() ? "-" : String.join(",", calls)) + " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1))
                + "," + hex4(getWord(STATE + RNG_2)));
    }

    /**
     * toolmaker:BLOCKS:BUILDING:FLAG[:fail] (hexadecimal) runs the toolmaker's handler 0x42e522 for the building in slot 1 (the item BUILDING, 36
     * digits, its bytes at +0xe to +0x11 replaced by the pointer to the flag item) with the flag's bytes +0x42 to +0x45 FLAG (8 digits). The worker
     * request 0x42be63 is recorded and skipped; with fail it leaves the sign flag set and the word at its first stack slot 0xffff, as the
     * request does where its flag search runs out. It prints the flag's four bytes and the request as JOB/TOOL/TOOL.
     */
    private void toolmaker(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld(f[0]);
        miniBuildings("1=" + f[1]);
        long flagItem = MINI_FLAGS + 0x46L;
        putInt(MINI_BUILDINGS + 0x12 + 0xe, flagItem);
        for (int i = 0; i < 4; i++) {
            emu.writeMemory(toAddr(flagItem + 0x42 + i), new byte[] {(byte) Integer.parseInt(f[2].substring(2 * i, 2 * i + 2), 16)});
        }
        boolean fail = f.length > 3 && f[3].equals("fail");
        putInt(REGISTERS + 0x24, MINI_BUILDINGS + 0x12);
        putWord(REGISTERS + 8, 1);
        java.util.List<String> calls = new java.util.ArrayList<>();
        runHooked(0x42e522, pc -> {
            try {
                calls.add("req=" + Integer.toHexString((int) getInt(REGISTERS)) + "/" + Integer.toHexString((int) getInt(REGISTERS + 0x18)) + "/"
                        + Integer.toHexString((int) getInt(REGISTERS + 0x1c)));
                emu.writeRegister("SF", fail ? 1 : 0);
                if (fail) {
                    // The exhausted search leaves the generation counter at 0xffff (0x42c720, 0x42c75d), which the handler reads as bit 6.
                    putWord(REGISTERS, 0xffff);
                }
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x42be63);
        println("EMU toolmaker in=" + rest.toUpperCase() + " flag=" + hex(flagItem + 0x42, 4) + " calls=" + (calls.isEmpty() ? "-" : String.join(",", calls)));
    }

    /**
     * granite:BLOCKS:TYPE:PLAYER (hexadecimal) runs the start routine of the miner (0x43dae0) up to the digging byte it writes (0x43dbb9) for a
     * miner of PLAYER in the mine of the type TYPE (building slot 1, the miner's node the node its link names). It prints the blocks after the
     * run as warn does.
     */
    private void granite(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld(f[0]);
        int type = Integer.parseInt(f[1], 16);
        int player = Integer.parseInt(f[2], 16);
        int node = 2 * 256 + 3 * 4;
        putInt(MINI_SETTLER + 4, node);
        emu.writeMemory(toAddr(MINI_SETTLER), new byte[] {(byte) player});
        putWord(MINI_MAP + node, 1);
        emu.writeMemory(toAddr(MINI_BUILDINGS + 0x12 + 4), new byte[] {(byte) (type << 2 | player)});
        putInt(REGISTERS + 0x24, MINI_SETTLER);
        putInt(REGISTERS + 0x2c, MINI_MAP);
        runTo(0x43dae0, 0x43dbb9);
        println("EMU granite in=" + rest.toUpperCase() + " blocks=" + miniBlocks());
    }

    /**
     * mineempty:BLOCKS:TYPE:PLAYER:WORD[:TIMER] (hexadecimal) runs the stretch 9 of the miner (0x43463a) for a miner at the mine of the type TYPE of PLAYER
     * (building slot 1 at the node 3,2) whose word at 12 is WORD, with the miner's timer TIMER (0 where none). The message routine 0x431c31 and the take-down 0x4617fd are recorded and
     * skipped. It prints the mine's word at 12 after the run, the take-down as X,Y, and the message as CODE/NODE/PLAYER.
     */
    private void mineempty(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld(f[0]);
        int type = Integer.parseInt(f[1], 16);
        int player = Integer.parseInt(f[2], 16);
        int node = 2 * 256 + 3 * 4;
        putInt(MINI_SETTLER + 4, node);
        emu.writeMemory(toAddr(MINI_SETTLER + 0xb), new byte[] {9});
        putWord(MINI_MAP + node, 1);
        putInt(MINI_BUILDINGS + 0x12, node);
        emu.writeMemory(toAddr(MINI_BUILDINGS + 0x12 + 4), new byte[] {(byte) (type << 2 | player)});
        putWord(MINI_BUILDINGS + 0x12 + 0xc, Integer.parseInt(f[3], 16));
        if (f.length > 4) {
            putWord(MINI_SETTLER + 2, Integer.parseInt(f[4], 16));
        }
        putInt(REGISTERS + 0x24, MINI_SETTLER);
        putInt(REGISTERS + 0x2c, MINI_MAP);
        java.util.List<String> calls = new java.util.ArrayList<>();
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        long pc = 0x43463a;
        String end;
        while (true) {
            long stop = runTo(pc, RETURN, 0x434345, 0x4617fd, 0x431c31);
            if (stop == RETURN || stop == 0x434345) {
                // 0x434345 is the loop's dispatch of the next stretch (the timer add did not carry), the return ends the turn.
                end = stop == RETURN ? "ret" : "next";
                break;
            }
            if (stop == 0x4617fd) {
                calls.add("rm=" + Integer.toHexString(getWord(REGISTERS)) + "," + Integer.toHexString(getWord(REGISTERS + 4)));
            } else {
                calls.add("msg=" + Integer.toHexString(getWord(REGISTERS)) + "/" + Long.toHexString(getInt(REGISTERS + 4)) + "/"
                        + Integer.toHexString(getWord(REGISTERS + 8)));
            }
            long sp = emu.readRegister("ESP").longValue();
            pc = getInt(sp);
            emu.writeRegister("ESP", sp + 4);
        }
        println("EMU mineempty in=" + rest.toUpperCase() + " word=" + Integer.toHexString(getWord(MINI_BUILDINGS + 0x12 + 0xc)) + " calls="
                + (calls.isEmpty() ? "-" : String.join(",", calls)) + " end=" + end + " settler=" + hex(MINI_SETTLER, 16));
    }

    /**
     * disasm:ADDRESS:COUNT (hexadecimal address, decimal count) prints the COUNT instructions that start at ADDRESS, one line each
     * "EMU disasm ADDRESS TEXT". It runs no code of the game: it reads the program's bytes, to place an address of the rule notes.
     */
    private void disasm(String rest) throws Exception {
        int colon = rest.indexOf(':');
        Address at = toAddr(Long.parseLong(rest.substring(0, colon), 16));
        int count = Integer.parseInt(rest.substring(colon + 1));
        disassemble(at);
        for (int index = 0; index < count; index++) {
            ghidra.program.model.listing.Instruction instruction = getInstructionAt(at);
            if (instruction == null) {
                println("EMU disasm " + at + " ?");
                break;
            }
            println("EMU disasm " + at + " " + instruction);
            at = instruction.getNext() == null ? at.add(instruction.getLength()) : instruction.getNext().getAddress();
        }
    }

    /**
     * makesettlers:BLOCKS (hexadecimal, the blocks as miniWorld) runs the settler supply's player routine Player_MakeSettlers (0x428a75) for each
     * of the four blocks in player order. A block without the castle bit (byte 2 bit 0) makes no settler. It prints the blocks after the
     * run as warn does.
     */
    private void makesettlers(String rest) throws Exception {
        miniWorld(rest);
        for (int p = 0; p < 4; p++) {
            putInt(REGISTERS + 0x30, miniBlock(p));
            call(0x428a75);
        }
        println("EMU makesettlers in=" + rest.toUpperCase() + " blocks=" + miniBlocks());
    }

    // The executor's task entries (the table at 0x46997a): the census and the pruning are ported; the others are recorded and skipped.
    private static final long SURVEY_ENTRY = 0x474da3L;
    private static final long[] EXECUTOR_TASKS = {0x47378aL, 0x474265L, 0x469a7aL, 0x46aacaL, 0x46c262L, 0x469db4L, 0x46bab8L};
    private static final long MINI_BITMAPS = 0x27500000L;
    private static final long MINI_SCRATCH = 0x27600000L;

    /**
     * Runs the executor's entry 0x46986d once for the block. The survey is recorded and skipped unless realSurvey; the census and the pruning run
     * unless they are skipped (realTasks false); the other tasks are always recorded and skipped. Returns what ran: survey, a task's address, or -.
     */
    private String runExecutor(long block, boolean realSurvey, boolean realTasks) throws Exception {
        putInt(REGISTERS + 0x30, block);
        java.util.List<Long> hooks = new java.util.ArrayList<>();
        if (!realSurvey) {
            hooks.add(SURVEY_ENTRY);
        }
        for (long task : EXECUTOR_TASKS) {
            boolean ported = task == 0x474265L || task == 0x46bab8L;
            if (!(ported && realTasks)) {
                hooks.add(task);
            }
        }
        String[] ran = {"-"};
        runHooked(0x46986d, pc -> ran[0] = pc == SURVEY_ENTRY ? "survey" : Long.toHexString(pc),
                hooks.stream().mapToLong(Long::longValue).toArray());
        return ran[0];
    }

    /**
     * executor:STATE:COUNT:TURNS (STATE and COUNT hexadecimal, the words +0x1b4 and +0x1b6 of player 1's block; TURNS decimal) runs the executor's
     * entry TURNS times with the survey and every task recorded and skipped. Each turn prints the state, the count, and what ran.
     */
    private void executor(String rest) throws Exception {
        String[] f = rest.split(":");
        int turns = Integer.parseInt(f[2]);
        prepare();
        zero(PLAYERS, 0xa000);
        long block = miniBlock(1);
        putWord(block + 0x1b4, Integer.parseInt(f[0], 16));
        putWord(block + 0x1b6, Integer.parseInt(f[1], 16));
        if (f.length > 3) {
            putWord(block + 0x1b8, Integer.parseInt(f[3], 16));
        }
        putInt(STATE + 0x1fe, 0x40000000L);
        for (int turn = 1; turn <= turns; turn++) {
            String ran = runExecutor(block, false, false);
            println("EMU executor in=" + rest.toUpperCase() + " turn=" + turn + " state=" + Integer.toHexString(getWord(block + 0x1b4))
                    + " count=" + Integer.toHexString(getWord(block + 0x1b6)) + " ran=" + ran
                    + (f.length > 3 ? " thr=" + Integer.toHexString(getWord(block + 0x1b8)) : ""));
        }
    }

    private int markSlots(String list, long bitmap) throws Exception {
        int count = 0;
        if (list == null || list.isEmpty() || list.equals("-")) {
            return 0;
        }
        for (String item : list.split(";")) {
            int slot = Integer.parseInt(item.split("=")[0], 16);
            long at = bitmap + slot / 8;
            int old = emu.readMemory(toAddr(at), 1)[0] & 0xff;
            emu.writeMemory(toAddr(at), new byte[] {(byte) (old | (0x80 >> (slot % 8)))});
            count = Math.max(count, slot + 1);
        }
        return count;
    }

    /**
     * census:BUILDINGS:SETTLERS:STORAGES:OWED (hexadecimal) runs the census task 0x474265 for player 1. BUILDINGS are SLOT=36 digits (18 bytes),
     * SETTLERS SLOT=32 digits (16 bytes), STORAGES SLOT=PP-W0,W1,...,W25 (the owner byte, the 26 stock words), OWED the bytes +0x164 and +0x165.
     * The words +0x3de and +0x3e2 start at 100 and fffe. It prints them (o=), then the words +0x33c (21), +0x366 (27), and +0x39c (26) of the block.
     */
    private void census(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        zero(MINI_BITMAPS, 0x1000);
        zero(MINI_SCRATCH, 0x100);
        long block = miniBlock(1);
        miniBuildings(f[0]);
        putInt(STATE + 0xa8, MINI_BITMAPS);
        putWord(STATE + 0x260, markSlots(f[0], MINI_BITMAPS));
        putInt(STATE + 0xa0, MINI_SETTLER);
        putInt(STATE + 0xac, MINI_BITMAPS + 0x100);
        if (!f[1].isEmpty() && !f[1].equals("-")) {
            for (String item : f[1].split(";")) {
                String[] p = item.split("=");
                byte[] bytes = new byte[16];
                for (int i = 0; i < 16; i++) {
                    bytes[i] = (byte) Integer.parseInt(p[1].substring(2 * i, 2 * i + 2), 16);
                }
                emu.writeMemory(toAddr(MINI_SETTLER + 16L * Integer.parseInt(p[0], 16)), bytes);
            }
        }
        putWord(STATE + 0x262, markSlots(f[1], MINI_BITMAPS + 0x100));
        putInt(STATE + 0xf4, MINI_BITMAPS + 0x200);
        if (!f[2].isEmpty() && !f[2].equals("-")) {
            for (String item : f[2].split(";")) {
                String[] p = item.split("=");
                int slot = Integer.parseInt(p[0], 16);
                String[] w = p[1].split("-");
                emu.writeMemory(toAddr(MINI_STORAGES + 0x78L * slot), new byte[] {(byte) Integer.parseInt(w[0], 16)});
                int[] stock = hexList(w[1], 26);
                for (int e = 0; e < 26; e++) {
                    putWord(MINI_STORAGES + 0x78L * slot + 6 + 2L * e, stock[e]);
                }
            }
        }
        putWord(STATE + 0x266, markSlots(f[2], MINI_BITMAPS + 0x200));
        putInt(STATE + 0xbc, MINI_SCRATCH);
        standMiniStores();
        int[] owed = hexList(f.length > 3 ? f[3] : "", 2);
        emu.writeMemory(toAddr(block + 0x164), new byte[] {(byte) owed[0], (byte) owed[1]});
        putWord(block + 0x3de, 0x100);
        putWord(block + 0x3e2, 0xfffe);
        putInt(REGISTERS + 0x30, block);
        call(0x474265);
        println("EMU census in=" + rest.toUpperCase() + " o=" + Integer.toHexString(getWord(block + 0x3de)) + ","
                + Integer.toHexString(getWord(block + 0x3e2)) + " a=" + wordsAt(block + 0x33c, 21) + " w=" + wordsAt(block + 0x366, 27) + " s="
                + wordsAt(block + 0x39c, 26));
    }

    /**
     * review:CURSOR:BUILDINGS:NODES:WORDS (hexadecimal) runs the building review 0x46aaca for player 1 on the 32 by 32 mini map. CURSOR is the word
     * +0x19a of the block. BUILDINGS are SLOT=36 digits (18 bytes) separated by ;. NODES are X,Y,A0,A1,A2,A3,B0,B1 separated by ; (the four bytes
     * of the node's record A and the first two of its record B). WORDS are FARMS,S0,...,S5 (the word +0x1a of the block and the stock words
     * +0x39c to +0x3a6). A storehouse's storage item (the pointer at 14 of its item) is a zeroed item of the storage table. The take-down
     * 0x4617fd is recorded and skipped; a farm's take-down lowers the word +0x1a as Building_Remove does, so the count falls as in a game. It prints the cursor after the run (cursor=), the budget left (left=), and the take-downs as X,Y (rm=).
     * The verb storereview takes a fifth part, STORE = STOCK/BYTE1/JOBLESS/FLAG/FOUND/COUNT, for the first storehouse of BUILDINGS: STOCK are OFFSET=VALUE
     * entries separated by + (the words of its storage item at the byte offsets, hexadecimal), BYTE1 the item's byte 1, JOBLESS its word +0x40, FLAG the bytes +0x42 and +0x44
     * of its flag (flag slot 1), FOUND two characters, - or + for whether the flag search 0x45d3ea and the pick 0x45d09b (both recorded and skipped, the sign flag
     * set for -) find another storage, and COUNT the word +0x1b2 of player 1's block. It prints b1= (the item's byte 1), f42= and f44= (the flag's bytes), c= (the word +0x1b2),
     * and calls= (fs for each flag search and sp for each pick, with the flag slot they are given).
     */
    private void review(String rest, boolean stores) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        zero(MINI_BITMAPS, 0x1000);
        putInt(STATE + OBJECT_SIZES_POINTER, OBJECT_SIZES);
        call(SPIRAL_BUILDER);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        long block = miniBlock(1);
        miniBuildings(f[1]);
        putInt(STATE + 0xa8, MINI_BITMAPS);
        putWord(STATE + 0x260, markSlots(f[1], MINI_BITMAPS));
        if (!f[1].isEmpty() && !f[1].equals("-")) {
            for (String item : f[1].split(";")) {
                int slot = Integer.parseInt(item.split("=")[0], 16);
                if (((emu.readMemory(toAddr(MINI_BUILDINGS + 0x12L * slot + 4), 1)[0] >> 2) & 0x1f) == 10) {
                    putInt(MINI_BUILDINGS + 0x12L * slot + 0xe, MINI_STORAGES + 0x78L * (8 + slot));
                }
            }
        }
        if (!f[2].isEmpty() && !f[2].equals("-")) {
            for (String node : f[2].split(";")) {
                String[] p = node.split(",");
                long at = MINI_MAP + Long.parseLong(p[1], 16) * 8 * 32 + Long.parseLong(p[0], 16) * 4L;
                for (int i = 0; i < 4; i++) {
                    emu.writeMemory(toAddr(at + i), new byte[] {(byte) Integer.parseInt(p[2 + i], 16)});
                }
                for (int i = 0; i < 2; i++) {
                    emu.writeMemory(toAddr(at + 4 * 32 + i), new byte[] {(byte) Integer.parseInt(p[6 + i], 16)});
                }
            }
        }
        int[] words = hexList(f[3], 7);
        putWord(block + 0x1a, words[0]);
        for (int i = 0; i < 6; i++) {
            putWord(block + 0x39c + 2L * i, words[1 + i]);
        }
        putWord(block + 0x19a, Integer.parseInt(f[0], 16));
        standMiniStores();
        putInt(REGISTERS + 0x30, block);
        java.util.List<String> removed = new java.util.ArrayList<>();
        java.util.List<String> searches = new java.util.ArrayList<>();
        long storeItem = 0;
        String foundBits = "--";
        if (stores) {
            String[] g = (f.length > 4 ? f[4] : "").split("/", -1);
            for (String item : f[1].split(";")) {
                int slot = Integer.parseInt(item.split("=")[0], 16);
                if (storeItem == 0 && ((emu.readMemory(toAddr(MINI_BUILDINGS + 0x12L * slot + 4), 1)[0] >> 2) & 0x1f) == 10) {
                    storeItem = MINI_STORAGES + 0x78L * (8 + slot);
                }
            }
            if (!g[0].isEmpty()) {
                for (String stock : g[0].split("\\+")) {
                    String[] pair = stock.split("=");
                    putWord(storeItem + Long.parseLong(pair[0], 16), Integer.parseInt(pair[1], 16));
                }
            }
            emu.writeMemory(toAddr(storeItem + 1), new byte[] {(byte) Integer.parseInt(g[1], 16)});
            putWord(storeItem + 0x40, Integer.parseInt(g[2], 16));
            String[] bytes = g[3].split(",");
            long flagItem = MINI_FLAGS + 0x46L;
            emu.writeMemory(toAddr(flagItem + 0x42), new byte[] {(byte) Integer.parseInt(bytes[0], 16)});
            emu.writeMemory(toAddr(flagItem + 0x44), new byte[] {(byte) Integer.parseInt(bytes[1], 16)});
            foundBits = g[4];
            putWord(block + 0x1b2, Integer.parseInt(g[5], 16));
        }
        final String found = foundBits;
        runHooked(0x46aaca, pc -> {
            try {
                if (pc == 0x45d3ea || pc == 0x45d09b) {
                    // The flag search and the pick are given the flag item's pointer at +0x24; the answer's sign flag is the scenario's.
                    searches.add((pc == 0x45d3ea ? "fs" : "sp") + (getInt(REGISTERS + 0x24) - MINI_FLAGS) / 0x46);
                    emu.writeRegister("SF", found.charAt(pc == 0x45d3ea ? 0 : 1) == '-' ? 1 : 0);

                    return;
                }
                int x = getWord(REGISTERS);
                int y = getWord(REGISTERS + 4);
                removed.add(x + "," + y);
                // Building_Remove lowers the finished-type count of the building it takes down (+0x2 + 2 * type, +0x1a for the farm, type 12) in
                // the block of the building's owner, on its finished-building branch only: the item's owner (byte 4, bits 0 to 1) is the reviewed
                // player 1 and its site bit (byte 4, bit 7) is clear.
                if (!f[1].isEmpty() && !f[1].equals("-")) {
                    for (String item : f[1].split(";")) {
                        byte[] raw = java.util.HexFormat.of().parseHex(item.split("=")[1]);
                        int position = (raw[0] & 0xff) | ((raw[1] & 0xff) << 8);
                        if (((position >> 2) & 31) == x && (position >> 8) == y && ((raw[4] >> 2) & 0x1f) == 12 && (raw[4] & 3) == 1
                                && (raw[4] & 0x80) == 0) {
                            putWord(block + 0x1a, getWord(block + 0x1a) - 1);
                        }
                    }
                }
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x4617fd, 0x45d3ea, 0x45d09b);
        println("EMU " + (stores ? "storereview" : "review") + " in=" + rest.toUpperCase() + " cursor=" + Integer.toHexString(getWord(block + 0x19a)) + " left="
                + Integer.toHexString(getWord(REGISTERS + 0x1c)) + " rm=" + (removed.isEmpty() ? "-" : String.join(";", removed))
                + (stores
                        ? " b1=" + hex(storeItem + 1, 1) + " f42=" + hex(MINI_FLAGS + 0x46L + 0x42, 1) + " f44=" + hex(MINI_FLAGS + 0x46L + 0x44, 1) + " c="
                                + Integer.toHexString(getWord(block + 0x1b2)) + " calls=" + (searches.isEmpty() ? "-" : String.join(",", searches))
                        : ""));
    }

    /**
     * aiattack:RNG:WORDS:STOCK:LISTS:BUILDINGS:NODES:SETTLERS:COUNTED (hexadecimal) runs the attack task 0x46c262 for player 1 on the 32 by 32
     * mini map. RNG are the generator's three words. WORDS are STRENGTHRATIO,LEVEL,K0,K1,K2,K3,K4,THRESHOLD,W192,W194,W190,MORALE,STRENGTH (the
     * words +0x186, +0x1aa, -0xe to -6, +0x1ae, +0x192, +0x194, +0x190, +0x184, and the dword +0x11a). STOCK are the stock words +0x3ae, +0x3b0,
     * +0x3b4, and +0x3b6. LISTS are G=X,Y,MARK;X,Y,MARK... separated by / for the attack goal G 0 to 8 (goal 26 + G), entries from entry 0.
     * BUILDINGS are SLOT=36 digits (18 bytes) and NODES X,Y,A0,A1,A2,A3,B0,B1, as the verb review; SETTLERS are SLOT=32 digits (16 bytes).
     * COUNTED are LISTED,TOTAL, the words +0x128 and +0x132 that the count of knights 0x444780 leaves (the routine is recorded and skipped, as
     * are the ring searches 0x478f2b, the scorer dispatch 0x4709c6, and the launch 0x44ad82). It prints the calls in order (ev=: S the survey
     * 0x474da3, R(x,y) the searches, C(x,y) the count, A(n) the launch with the count the task stored at +0x136), the generator's words (g=),
     * the goal's lists after the run (l=, GOAL:X,Y,MARK for each entry with a mark), the target words (+0xfc, +0xfe, +0x134), the first 8 bytes
     * of the map after the run (m=: record A of the nodes (0,0) and (1,0)), and the map's row shift (s=, the word +0x30). Each time the task forms
     * the address of a node from the target words (0x46c949) the calls hold NX,Y=OFFSET:BYTES, the byte offset from the map's start and the six bytes
     * there (? where the emulator cannot read them).
     */
    private void aiattack(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        zero(MINI_BITMAPS, 0x1000);
        zero(MINI_SCRATCH, 0x100);
        putInt(STATE + OBJECT_SIZES_POINTER, OBJECT_SIZES);
        call(SPIRAL_BUILDER);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        int[] rng = hexList(f[0], 3);
        for (int i = 0; i < 3; i++) {
            putWord(STATE + RNG_0 + 2L * i, rng[i]);
        }
        long block = miniBlock(1);
        String[] w = f[1].split(",", -1);
        putWord(block + 0x186, Integer.parseInt(w[0], 16));
        putWord(block + 0x1aa, Integer.parseInt(w[1], 16));
        for (int i = 0; i < 5; i++) {
            putWord(block - 0xe + 2L * i, Integer.parseInt(w[2 + i], 16));
        }
        putWord(block + 0x1ae, Integer.parseInt(w[7], 16));
        putWord(block + 0x192, Integer.parseInt(w[8], 16));
        putWord(block + 0x194, Integer.parseInt(w[9], 16));
        putWord(block + 0x190, Integer.parseInt(w[10], 16));
        putWord(block + 0x184, Integer.parseInt(w[11], 16));
        putInt(block + 0x11a, Long.parseLong(w[12], 16));
        int[] stock = hexList(f[2], 4);
        putWord(block + 0x3ae, stock[0]);
        putWord(block + 0x3b0, stock[1]);
        putWord(block + 0x3b4, stock[2]);
        putWord(block + 0x3b6, stock[3]);
        if (!f[3].isEmpty() && !f[3].equals("-")) {
            for (String list : f[3].split("/")) {
                String[] g = list.split("=");
                int goal = 26 + Integer.parseInt(g[0], 16);
                String[] entries = g[1].split(";");
                for (int e = 0; e < entries.length; e++) {
                    int[] v = hexList(entries[e], 3);
                    long at = block + 0x434 + 48L * goal + 6L * e;
                    putWord(at, v[2]);
                    putWord(at + 2, v[0]);
                    putWord(at + 4, v[1]);
                }
            }
        }
        miniBuildings(f[4]);
        if (!f[5].isEmpty() && !f[5].equals("-")) {
            for (String node : f[5].split(";")) {
                String[] p = node.split(",");
                long at = MINI_MAP + Long.parseLong(p[1], 16) * 8 * 32 + Long.parseLong(p[0], 16) * 4L;
                for (int i = 0; i < 4; i++) {
                    emu.writeMemory(toAddr(at + i), new byte[] {(byte) Integer.parseInt(p[2 + i], 16)});
                }
                for (int i = 0; i < 2; i++) {
                    emu.writeMemory(toAddr(at + 4 * 32 + i), new byte[] {(byte) Integer.parseInt(p[6 + i], 16)});
                }
            }
        }
        putInt(STATE + 0xa0, MINI_SETTLER);
        if (!f[6].isEmpty() && !f[6].equals("-")) {
            for (String item : f[6].split(";")) {
                String[] p = item.split("=");
                byte[] bytes = new byte[16];
                for (int i = 0; i < 16; i++) {
                    bytes[i] = (byte) Integer.parseInt(p[1].substring(2 * i, 2 * i + 2), 16);
                }
                emu.writeMemory(toAddr(MINI_SETTLER + 16L * Integer.parseInt(p[0], 16)), bytes);
            }
        }
        int[] counted = hexList(f[7], 2);
        putInt(STATE + 0xbc, MINI_SCRATCH);
        putInt(REGISTERS + 0x30, block);
        java.util.List<String> events = new java.util.ArrayList<>();
        // The chance word (the frame's word +0) and the draw (its word +0x1c) after the first Rng_Step (0x466ade) at 0x46c3f0 are read at 0x46c3f5.
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        long[] hooks = {0x474da3, 0x478f2b, 0x4709c6, 0x444780, 0x44ad82};
        long[] stops = new long[hooks.length + 3];
        stops[0] = RETURN;
        stops[1] = 0x46c3f5L;
        // 0x46c949: the node address the target words give is formed (the frame's dword +0x1c, in bytes from the map's start).
        stops[2] = 0x46c949L;
        System.arraycopy(hooks, 0, stops, 3, hooks.length);
        long at0 = 0x46c262L;
        while (true) {
            long pc = runTo(at0, stops);
            if (pc == RETURN) {
                break;
            }
            if (pc == 0x46c949L) {
                long offset = getInt(REGISTERS + 0x1c);
                String bytes;
                try {
                    bytes = hex(MINI_MAP + offset, 6);
                } catch (Exception e) {
                    bytes = "?";
                }
                events.add("N" + Integer.toHexString(getWord(block + 0xfc)) + "," + Integer.toHexString(getWord(block + 0xfe)) + "="
                        + Long.toHexString(offset) + ":" + bytes);
                emu.clearBreakpoint(toAddr(pc));
                emu.step(monitor);
                at0 = emu.readRegister(emu.getPCRegister()).longValue();
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                continue;
            }
            if (pc == 0x46c3f5L) {
                events.add("P" + Integer.toHexString(getWord(REGISTERS)) + "/" + Integer.toHexString(getWord(REGISTERS + 0x1c)));
                emu.clearBreakpoint(toAddr(0x46c3f5L));
                stops[1] = RETURN;
                at0 = pc;
                continue;
            }
            try {
                String at = "(" + getWord(block + 0xfc) + "," + getWord(block + 0xfe) + ")";
                if (pc == 0x474da3L) {
                    events.add("S");
                } else if (pc == 0x478f2bL) {
                    events.add("R" + at);
                } else if (pc == 0x444780L) {
                    events.add("C" + at);
                    putWord(block + 0x128, counted[0]);
                    putWord(block + 0x132, counted[1]);
                } else if (pc == 0x44ad82L) {
                    events.add("A(" + Integer.toHexString(getWord(block + 0x136)) + ")");
                }
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
            long sp = emu.readRegister("ESP").longValue();
            at0 = getInt(sp);
            emu.writeRegister("ESP", sp + 4);
            if (at0 == RETURN) {
                break;
            }
        }
        StringBuilder lists = new StringBuilder();
        for (int goal = 26; goal < 35; goal++) {
            for (int e = 0; e < 8; e++) {
                long at = block + 0x434 + 48L * goal + 6L * e;
                if (getWord(at) != 0) {
                    lists.append(lists.length() == 0 ? "" : ";").append(goal - 26).append(":").append(Integer.toHexString(getWord(at + 2)))
                            .append(",").append(Integer.toHexString(getWord(at + 4))).append(",").append(Integer.toHexString(getWord(at)));
                }
            }
        }
        println("EMU aiattack in=" + rest.toUpperCase() + " ev=" + (events.isEmpty() ? "-" : String.join(" ", events)) + " g="
                + wordsAt(STATE + RNG_0, 3) + " l=" + (lists.length() == 0 ? "-" : lists) + " t=" + Integer.toHexString(getWord(block + 0xfc))
                + "," + Integer.toHexString(getWord(block + 0xfe)) + "," + Integer.toHexString(getWord(block + 0x134)) + " m="
                + hex(MINI_MAP, 8) + " s=" + Integer.toHexString(getWord(STATE + 0x30)));
    }

    private String wordsAt(long at, int count) throws Exception {
        StringBuilder out = new StringBuilder();
        for (int i = 0; i < count; i++) {
            out.append(i == 0 ? "" : ",").append(Integer.toHexString(getWord(at + 2L * i)));
        }
        return out.toString();
    }

    /**
     * decay:ELAPSED:BLOCKS (hexadecimal) runs 0x42a74a, which copies the elapsed clock units ELAPSED (+0x288) and runs the threshold decay 0x42a7ac
     * for the four blocks. A block is BYTE2/OWNED/TOTAL/T0,T1,...,T24 (byte 2, the dwords +0x112 and +0x116, the 25 words +0x402 on).
     * It prints each block's 25 words and the word +0x1b8.
     */
    private void decay(String rest) throws Exception {
        String[] f = rest.split(":");
        miniWorld("");
        putWord(STATE + 0x288, Integer.parseInt(f[0], 16));
        String[] blocks = f[1].split(";");
        for (int p = 0; p < 4; p++) {
            long block = miniBlock(p);
            String[] b = blocks[p].split("/", -1);
            emu.writeMemory(toAddr(block + 2), new byte[] {(byte) Integer.parseInt(b[0], 16)});
            putInt(block + 0x112, Long.parseLong(b[1], 16));
            putInt(block + 0x116, Long.parseLong(b[2], 16));
            int[] timers = hexList(b[3], 25);
            for (int i = 0; i < 25; i++) {
                putWord(block + 0x402 + 2L * i, timers[i]);
            }
            if (b.length > 4) {
                putWord(block + 0x1b8, Integer.parseInt(b[4], 16));
            }
        }
        call(0x42a74a);
        StringBuilder out = new StringBuilder("EMU decay in=" + rest.toUpperCase());
        for (int p = 0; p < 4; p++) {
            out.append(" t").append(p).append("=").append(wordsAt(miniBlock(p) + 0x402, 25));
        }
        for (int p = 0; p < 4; p++) {
            out.append(" b").append(p).append("=").append(Integer.toHexString(getWord(miniBlock(p) + 0x1b8)));
        }
        println(out.toString());
    }

    /**
     * needs:ADDRS:SETS runs the routines ADDRS (hexadecimal, separated by +) one after the other for player 1's block on the mini world. SETS are
     * OFF=VALUE words of the block (hexadecimal, separated by ;), OFF/d=VALUE a dword, or - for none. It prints the 25 words +0x3d0 on (n=) and
     * every other word of the first 0x900 bytes of the block that a routine changed (d=OFF=VALUE;...).
     */
    private void needs(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        long block = miniBlock(1);
        if (!f[1].isEmpty() && !f[1].equals("-")) {
            for (String item : f[1].split(";")) {
                String[] p = item.split("=");
                if (p[0].endsWith("/d")) {
                    putInt(block + Long.parseLong(p[0].substring(0, p[0].length() - 2), 16), Long.parseLong(p[1], 16));
                } else {
                    putWord(block + Long.parseLong(p[0], 16), Integer.parseInt(p[1], 16));
                }
            }
        }
        standMiniStores();
        int[] before = new int[0x480];
        for (int i = 0; i < before.length; i++) {
            before[i] = getWord(block + 2L * i);
        }
        putInt(REGISTERS + 0x30, block);
        for (String addr : f[0].split("\\+")) {
            call(Long.parseLong(addr, 16));
        }
        StringBuilder diff = new StringBuilder();
        for (int i = 0; i < before.length; i++) {
            int now = getWord(block + 2L * i);
            if (now != before[i] && (i < 0x3d0 / 2 || i >= 0x402 / 2)) {
                diff.append(diff.length() == 0 ? "" : ";").append(Integer.toHexString(2 * i)).append("=").append(Integer.toHexString(now));
            }
        }
        println("EMU needs in=" + rest.toUpperCase() + " n=" + wordsAt(block + 0x3d0, 25) + " d=" + diff + " r=" + Long.toHexString(getInt(REGISTERS)));
    }

    // The pruned lists: the offset in the player block, the entry count, and the routine.
    private static final long[][] SITE_LISTS = {
        {0x464, 72, 0x46bb9a}, {0x644, 8, 0x46bb9a}, {0x704, 8, 0x46bb9a}, {0x614, 8, 0x46bd68}, {0x674, 24, 0x46bd68},
        {0x734, 64, 0x46bd68}, {0x914, 72, 0x46c19c}
    };

    /**
     * prune:CLASSES:NODES:LISTS (hexadecimal) runs the pruning task 0x46bab8 for player 1 on the 32 by 32 mini map. CLASSES is the class byte of the
     * object codes 0 to 15 as a string of 16 digits; NODES are X,Y,OWNER,OBJECT separated by ; (the owner code 0 to 7 of the node's byte 1 and
     * its object code); LISTS are L=X,Y,MARK;X,Y,MARK... separated by /, L the list 0 to 6 in the order of the program (+0x464, +0x644, +0x704,
     * +0x614, +0x674, +0x734, +0x914), its entries from entry 0. It prints each list as the entries with a mark left, ENTRY:MARK.
     */
    private void prune(String rest) throws Exception {
        String[] f = rest.split(":", -1);
        miniWorld("");
        long block = miniBlock(1);
        byte[] classes = new byte[128];
        for (int i = 0; i < f[0].length(); i++) {
            classes[i] = (byte) Character.digit(f[0].charAt(i), 16);
        }
        long table = MINI_SCRATCH + 0x1000;
        emu.writeMemory(toAddr(table), classes);
        putInt(STATE + 0xc8, table);
        if (!f[1].isEmpty() && !f[1].equals("-")) {
            for (String node : f[1].split(";")) {
                int[] n = hexList(node, 4);
                long at = MINI_MAP + (long) n[1] * 8 * 32 + n[0] * 4L;
                emu.writeMemory(toAddr(at + 1), new byte[] {(byte) (n[2] << 5)});
                emu.writeMemory(toAddr(at + 3), new byte[] {(byte) n[3]});
            }
        }
        if (!f[2].isEmpty() && !f[2].equals("-")) {
            for (String list : f[2].split("/")) {
                String[] p = list.split("=");
                long at = block + SITE_LISTS[Integer.parseInt(p[0], 16)][0];
                String[] entries = p[1].split(";");
                for (int e = 0; e < entries.length; e++) {
                    int[] v = hexList(entries[e], 3);
                    putWord(at + 6L * e, v[2]);
                    putWord(at + 6L * e + 2, v[0]);
                    putWord(at + 6L * e + 4, v[1]);
                }
            }
        }
        putInt(REGISTERS + 0x30, block);
        call(0x46bab8);
        StringBuilder out = new StringBuilder("EMU prune in=" + rest.toUpperCase());
        for (int l = 0; l < SITE_LISTS.length; l++) {
            out.append(" l").append(l).append("=");
            boolean first = true;
            for (int e = 0; e < SITE_LISTS[l][1]; e++) {
                int mark = getWord(block + SITE_LISTS[l][0] + 6L * e);
                if (mark != 0) {
                    out.append(first ? "" : ",").append(e).append(":").append(Integer.toHexString(mark));
                    first = false;
                }
            }
            if (first) {
                out.append("-");
            }
        }
        println(out.toString());
    }

    /**
     * cycle:N:S0,S1,S2:RNG:PASSES:PHASE:COMPUTERS[:FLAGS] runs PASSES passes of the phase step 0x4291c2 on the empty world of the verb update (the map of
     * gen:N:S0,S1,S2 with every node zero) from the phase PHASE (decimal) in a game of 49 phases. The pass whose phase would be 32 is skipped (the
     * routine of phase 32 is not run). COMPUTERS are PLAYER/INTELLIGENCE/STATE/COUNT separated by ; (decimal, decimal, hexadecimal, hexadecimal):
     * the computer players, whose castle bit is clear. The survey, the census, the pruning, and the settings task run (its call of the
     * recruiting routine 0x447770 is skipped); the other tasks are recorded and skipped. FLAGS (decimal, 0 without it) is the count of the flag
     * table (+0x25e), which the phase step compares with 50; no flag stands on the map. It prints
     * after each pass the phase, the generator's words, and each computer player's executor state and count.
     */
    private void cycle(String rest) throws Exception {
        String[] f = rest.split(":");
        worldTokens = java.util.Set.of("empty");
        searchWorld(new String[] {f[0], f[1], "", "", "1", "0"}, true, false);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        int[] rng = words(f[2]);
        int passes = Integer.parseInt(f[3]);
        int phase = Integer.parseInt(f[4]);
        String[] computers = f[5].split(";");
        for (int p = 0; p < 4; p++) {
            putInt(STATE + 0x64 + 4L * p, miniBlock(p));
            putWord(miniBlock(p), p);
        }
        int[] players = new int[computers.length];
        for (int c = 0; c < computers.length; c++) {
            String[] v = computers[c].split("/");
            int p = Integer.parseInt(v[0]);
            players[c] = p;
            long block = miniBlock(p);
            emu.writeMemory(toAddr(block + 2), new byte[] {(byte) 0xc0});
            putWord(block + 0x1ae, 13535 + 1300 * Integer.parseInt(v[1]));
            putWord(block + 0x1b4, Integer.parseInt(v[2], 16));
            putWord(block + 0x1b6, Integer.parseInt(v[3], 16));
        }
        zero(MINI_BITMAPS, 0x1000);
        zero(MINI_SCRATCH, 0x2000);
        putInt(STATE + 0xa8, MINI_BITMAPS);
        putInt(STATE + 0xac, MINI_BITMAPS + 0x100);
        putInt(STATE + 0xf4, MINI_BITMAPS + 0x200);
        putInt(STATE + 0xa0, MINI_SETTLER);
        putInt(STATE + 0xf0, MINI_STORAGES);
        putWord(STATE + 0x260, 0);
        putWord(STATE + 0x262, 0);
        putWord(STATE + 0x266, 0);
        putWord(STATE + 0x25e, f.length > 6 ? Integer.parseInt(f[6]) : 0);
        putInt(STATE + 0xbc, MINI_SCRATCH);
        long table = MINI_SCRATCH + 0x1000;
        putInt(STATE + 0xc8, table);
        putInt(STATE + 0x1fe, 0x40000000L);
        putWord(STATE + 0x286, 49);
        putWord(STATE + 0x26c, phase);
        putWord(STATE + RNG_0, rng[0]);
        putWord(STATE + RNG_1, rng[1]);
        putWord(STATE + RNG_2, rng[2]);
        for (int pass = 1; pass <= passes; pass++) {
            int now = getWord(STATE + 0x26c);
            if ((now + 1) % 49 == 32) {
                putWord(STATE + 0x26c, 32);
            } else {
                long[] hooks = {0x447770L, 0x469a7aL, 0x46aacaL, 0x46c262L, 0x469db4L};
                runHooked(0x4291c2, pc -> { }, hooks);
            }
            StringBuilder out = new StringBuilder("EMU cycle in=" + rest.toUpperCase() + " pass=" + pass + " phase=" + getWord(STATE + 0x26c)
                    + " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2)));
            for (int p : players) {
                out.append(" p").append(p).append("=").append(Integer.toHexString(getWord(miniBlock(p) + 0x1b4))).append("/")
                        .append(Integer.toHexString(getWord(miniBlock(p) + 0x1b6)));
            }
            println(out.toString());
        }
    }

    // The stride of the player blocks that the player setup 0x42055e steps by, and the clock step while the clock runs (2.0).
    private static final long BLOCK_STRIDE = 0x21b4;
    private static final long RUNNING_CLOCK_STEP = 0x20000L;

    /**
     * seeded:N:S0,S1,S2:PLAYERS:PASSES:EVERY starts a free game on the map of gen:N:S0,S1,S2 and runs PASSES whole passes of it. PLAYERS are the
     * start parameters of the seats 0 to 3 as BYTE/LEVEL/INTELLIGENCE/RATE (decimal, separated by ;): the start byte (12 for a person, 1 to 11 for a
     * computer player's character), the start stock level, the intelligence, and the settler rate. The start runs the original's own
     * Map_SetGeometry (0x42195c, again, for the numbers it derives from the players), MapGen_InitParams (0x421530, which clears the item tables
     * and takes their dummies), and player setup (0x42055e). A pass is the clock 8 units on, the routines of 0x4286d8 without the ambient sounds
     * (0x428985, which draw for each view), the phase step 0x4291c2 with everything it calls, and the three item table passes. It prints the
     * generator at the start, a line for each castle a computer player's executor places (the call at 0x474d9d: the pass, the clock, the phase,
     * the node), and after every EVERY passes and the last one the phase, the generator, the count of the flag table, and the executor state and
     * count of each computer player.
     */
    private void seeded(String rest) throws Exception {
        String[] f = rest.split(":");
        String label = "seeded in=" + rest.toUpperCase();
        generate(f[0] + ":" + f[1], false);
        int[] rng = {getWord(STATE + RNG_0), getWord(STATE + RNG_1), getWord(STATE + RNG_2)};
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        zero(PLAYERS, 0xb000);
        zero(TABLES, 0x80000);
        zero(0x26000000L, 0x30000);
        putInt(STATE + 0x352, 2);
        putInt(STATE + 0x78, PLAYERS + 0xa000);
        putInt(STATE + 0x7c, PLAYERS + 0xa400);
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, TABLES + 0x10000);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        putInt(STATE + 0xa8, TABLES + 0x30000);
        putInt(STATE + 0xa0, TABLES + 0x40000);
        putInt(STATE + 0xac, TABLES + 0x50000);
        putInt(STATE + 0xf0, TABLES + 0x60000);
        putInt(STATE + 0xf4, TABLES + 0x70000);
        putInt(STATE + 0xb4, 0x26000000L);
        putInt(STATE + 0xb8, 0x26010000L);
        putInt(STATE + 0xbc, 0x26020000L);
        putInt(STATE + 0xdc, 0x41e615L);
        putWord(STATE + 0x258, 512);
        putWord(STATE + 0x25a, 512);
        putWord(STATE + 0x25c, 2048);
        putWord(STATE + 0x264, 256);
        putInt(STATE + 0x1fe, RUNNING_CLOCK_STEP);
        String[] seats = f[2].split(";");
        boolean[] computer = new boolean[4];
        for (int p = 0; p < 4; p++) {
            putInt(STATE + 0x64 + 4L * p, seatBlock(p));
            byte[] start = new byte[4];
            if (p < seats.length) {
                String[] v = seats[p].split("/");
                for (int i = 0; i < 4; i++) {
                    start[i] = (byte) Integer.parseInt(v[i]);
                }
            }
            computer[p] = start[0] > 0 && start[0] < 12;
            emu.writeMemory(toAddr(STATE + 0x1d6 + 4L * p), start);
        }
        call(0x42195c);
        // The map generation stopped the routine after its first two stores; here it runs to its end.
        emu.clearBreakpoint(toAddr(0x421546));
        call(0x421530);
        call(0x42055e);
        for (int view = 0; view < 2; view++) {
            putInt(getInt(STATE + 0x78 + 4L * view) + 0x82, seatBlock(0));
        }
        putWord(STATE + RNG_0, rng[0]);
        putWord(STATE + RNG_1, rng[1]);
        putWord(STATE + RNG_2, rng[2]);
        int passes = Integer.parseInt(f[3]);
        int every = Integer.parseInt(f[4]);
        println("EMU " + label + " start rng=" + hex4(rng[0]) + "," + hex4(rng[1]) + "," + hex4(rng[2]) + " flags=" + getWord(STATE + 0x25e));
        int[] pass = {0};
        watches.put(0x474d9dL, () -> {
            long block = getInt(REGISTERS + 0x30);
            println("EMU " + label + " castle=" + getWord(block) + " pass=" + pass[0] + " clock=" + getWord(STATE + 0x204) + " phase="
                    + getWord(STATE + PHASE) + " node=" + getWord(block + 0xfc) + "," + getWord(block + 0xfe));
        });
        for (pass[0] = 1; pass[0] <= passes; pass[0]++) {
            int clock = (8 * pass[0]) & 0xffff;
            putWord(STATE + 0x204, clock);
            putWord(STATE + CLOCK, clock);
            putWord(STATE + ELAPSED, 8);
            putWord(STATE + 0x288, getWord(STATE + 0x288) + 8);
            call(0x428728);
            call(0x428d10);
            for (int p = 0; p < 4; p++) {
                putInt(REGISTERS + 0x30, seatBlock(p));
                call(0x428a75);
            }
            call(0x4291c2);
            call(0x46414d);
            call(0x42cb2d);
            call(0x42f3d9);
            if (statistics) {
                recordStatistics(pass[0]);
                statisticsApplied = true;
            }
            if (pass[0] % every == 0 || pass[0] == passes) {
                StringBuilder out = new StringBuilder("EMU " + label + " pass=" + pass[0] + " phase=" + getWord(STATE + PHASE) + " rng="
                        + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2))
                        + " flags=" + getWord(STATE + 0x25e));
                for (int p = 0; p < 4; p++) {
                    if (computer[p]) {
                        out.append(" p").append(p).append("=").append(Integer.toHexString(getWord(seatBlock(p) + 0x1b4))).append("/")
                                .append(Integer.toHexString(getWord(seatBlock(p) + 0x1b6)));
                    }
                }
                println(out.toString());
            }
        }
    }

    private static final int STAT_CATEGORIES = 4;
    private static final int STAT_RINGS = 4;
    private static final int SHARE_ENTRIES = 0x70;
    private static final int GOODS_ENTRIES = 0x78;
    private static final int GOODS = 26;

    /**
     * stats:PASSES:WINNER:CHANGES runs the statistics routine 0x425cb9 alone on four zeroed player blocks, once in each of PASSES passes of 8
     * clock units, from the clock 0 and the counters Game_ResetCounters (0x42593a) leaves, in a free game (+0x352 2). WINNER is the word +0x5e
     * at the start, as the player setup 0x42055e leaves it: -1, or 0 for a game where no other player is in the game. CHANGES are
     * PASS=P,FIELD,VALUE separated by ;, each written into the block of player P before that pass: land (+0x112), build (+0x116), strength
     * (+0x11a), morale (+0x184), and made and the number of a good (the byte -0x6f + good). The form random@SEED writes random values into
     * all of them before the first pass and after each pass that recorded something. After the last pass it prints each ring that holds a byte other than
     * 0, without the zero bytes at its end: "shares ring=P,C,R" for the player, the category (0 overall, 1 land, 2 buildings, 3 strength), and
     * the ring (0 to 3), and "goods ring=P,G" for the good G.
     */
    private void stats(String rest) throws Exception {
        String[] parts = rest.split(":");
        int passes = Integer.parseInt(parts[0]);
        zero(STATE, 0x400);
        zero(PLAYERS, 0xb000);
        putInt(STATE + 0x352, 2);
        for (int p = 0; p < 4; p++) {
            putInt(STATE + 0x64 + 4L * p, seatBlock(p));
            putWord(seatBlock(p), p);
        }
        prepare();
        call(0x42593a);
        putWord(STATE + 0x5e, Integer.parseInt(parts[1]) & 0xffff);
        java.util.Random random = parts[2].startsWith("random@") ? new java.util.Random(Long.parseLong(parts[2].substring(7))) : null;
        boolean due = true;
        for (int pass = 1; pass <= passes; pass++) {
            if (random != null) {
                if (due) {
                    randomStatistics(random);
                }
            } else {
                for (String change : parts[2].split(";")) {
                    String[] pair = change.split("=");
                    if (pair.length == 2 && Integer.parseInt(pair[0]) == pass) {
                        writeStatistic(pair[1].split(","));
                    }
                }
            }
            putWord(STATE + CLOCK, (8 * pass) & 0xffff);
            due = recordStatistics(pass);
        }
        for (int p = 0; p < 4; p++) {
            for (int c = 0; c < STAT_CATEGORIES; c++) {
                for (int r = 0; r < STAT_RINGS; r++) {
                    printRing("shares ring=" + p + "," + c + "," + r, seatBlock(p) + 0xac4 + SHARE_ENTRIES * ((long) STAT_RINGS * c + r), SHARE_ENTRIES);
                }
            }
            for (int g = 1; g <= GOODS; g++) {
                printRing("goods ring=" + p + "," + g, seatBlock(p) + 0x11c4 + (long) GOODS_ENTRIES * (g - 1), GOODS_ENTRIES);
            }
        }
    }

    private void writeStatistic(String[] change) throws Exception {
        long block = seatBlock(Integer.parseInt(change[0]));
        long value = Long.parseLong(change[2]);
        switch (change[1]) {
            case "land" -> putInt(block + 0x112, value);
            case "build" -> putInt(block + 0x116, value);
            case "strength" -> putInt(block + 0x11a, value);
            case "morale" -> putWord(block + 0x184, (int) value);
            default -> emu.writeMemory(toAddr(block - 0x6f + Integer.parseInt(change[1].substring(4))), new byte[] {(byte) value});
        }
    }

    private void randomStatistics(java.util.Random random) throws Exception {
        for (int p = 0; p < 4; p++) {
            long block = seatBlock(p);
            for (int field : new int[] {0x112, 0x116, 0x11a}) {
                putInt(block + field, random.nextInt(4) == 0 ? 0 : random.nextInt(1 << (1 + random.nextInt(18))));
            }
            putWord(block + 0x184, random.nextInt(0x10000));
            for (int g = 1; g <= GOODS; g++) {
                emu.writeMemory(toAddr(block - 0x6f + g), new byte[] {(byte) (random.nextInt(3) == 0 ? random.nextInt(256) : 0)});
            }
        }
    }

    private void printRing(String name, long address, int length) throws Exception {
        String ring = hex(address, length).replaceFirst("(00)+$", "");
        if (!ring.isEmpty()) {
            println("EMU stats " + name + " bytes=" + ring);
        }
    }

    /**
     * Runs the statistics routine 0x425cb9 at the clock the pass left and tells whether it recorded anything. It prints a line then: in= the land, the
     * weight of the buildings, the strength, and the morale of each player before the call, made= each goods counter that was not 0 before the call as
     * player.good.count, marks= the byte +0x380, winner= the word +0x5e, told= the byte +0x381, at= the index of each share ring and of the goods rings, and
     * shares= the entry the share check wrote into the first ring, the four players of each category (overall, land, buildings, strength), or - where the
     * pass ran only the goods turn. A pass that ran the goods turn has produced=, each goods ring entry that is not 0 as player.good.count, or - for none.
     */
    private boolean recordStatistics(int pass) throws Exception {
        int shareMark = getWord(STATE + 0x20e);
        int goodsMark = getWord(STATE + 0x210);
        StringBuilder before = new StringBuilder(" in=");
        StringBuilder made = new StringBuilder();
        long[] blocks = new long[4];
        for (int p = 0; p < 4; p++) {
            blocks[p] = getInt(STATE + 0x64 + 4L * p);
            before.append(p == 0 ? "" : ";").append(getInt(blocks[p] + 0x112)).append(",").append(getInt(blocks[p] + 0x116)).append(",")
                    .append(getInt(blocks[p] + 0x11a)).append(",").append(getWord(blocks[p] + 0x184));
            byte[] counters = emu.readMemory(toAddr(blocks[p] - 0x6e), GOODS);
            for (int g = 1; g <= GOODS; g++) {
                if (counters[g - 1] != 0) {
                    made.append(made.length() == 0 ? "" : ";").append(p).append(".").append(g).append(".").append(counters[g - 1] & 0xff);
                }
            }
        }
        call(0x425cb9);
        boolean shared = getWord(STATE + 0x20e) != shareMark;
        boolean goods = getWord(STATE + 0x210) != goodsMark;
        if (!shared && !goods) {
            return false;
        }
        StringBuilder out = new StringBuilder("EMU stats pass=" + pass + " clock=" + getWord(STATE + CLOCK));
        out.append(before).append(" made=").append(made.length() == 0 ? "-" : made)
                .append(" marks=").append(hex(STATE + 0x380, 1)).append(" winner=").append((short) getWord(STATE + 0x5e))
                .append(" told=").append(hex(STATE + 0x381, 1)).append(" at=");
        for (int field : new int[] {0x320, 0x322, 0x324, 0x326, 0x32e}) {
            out.append(field == 0x320 ? "" : ",").append(getWord(STATE + field));
        }
        out.append(" shares=");
        for (int c = 0; shared && c < STAT_CATEGORIES; c++) {
            for (int p = 0; p < 4; p++) {
                out.append(p > 0 ? "," : c > 0 ? "/" : "").append(emu.readMemory(
                        toAddr(blocks[p] + 0xac4 + (long) SHARE_ENTRIES * STAT_RINGS * c + getWord(STATE + 0x320)), 1)[0] & 0xff);
            }
        }
        out.append(shared ? "" : "-");
        if (goods) {
            StringBuilder produced = new StringBuilder();
            for (int p = 0; p < 4; p++) {
                for (int g = 1; g <= GOODS; g++) {
                    int count = emu.readMemory(toAddr(blocks[p] + 0x11c4 + (long) GOODS_ENTRIES * (g - 1) + getWord(STATE + 0x32e)), 1)[0] & 0xff;
                    if (count != 0) {
                        produced.append(produced.length() == 0 ? "" : ";").append(p).append(".").append(g).append(".").append(count);
                    }
                }
            }
            out.append(" produced=").append(produced.length() == 0 ? "-" : produced);
        }
        println(out.toString());
        return true;
    }

    private static long seatBlock(int player) {
        return PLAYERS + 0x1000 + BLOCK_STRIDE * player;
    }

    private static final int[] SEARCH_TERRAIN = {
        0x55, 0x55, 0x44, 0x67, 0x8a, 0xb5, 0xe5, 0x0b, 0xc0, 0xcc, 0x5c, 0x1c, 0x9a, 0xf8, 0x33
    };
    private static final int[] SEARCH_OBJECTS = {
        0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 8, 0x10, 0x18, 0x20, 0x30, 0x40, 0x48, 0x4c, 0x50, 0x53, 0x56, 0x5d, 0x67, 0x69, 0x70,
        0x78, 0x7f
    };

    /**
     * The world of the verbs search and actions: the map of the geometry gen:PARTS[0]:PARTS[1] rewritten from the generator of PARTS[5] (every node
     * zero where EMPTY), the building table, and the block of the player PARTS[4]; returns the block's address.
     */
    private long searchWorld(String[] parts, boolean empty, boolean own) throws Exception {
        int[] size = generate(parts[0] + ":" + parts[1], false);
        int width = size[1];
        int height = size[2];
        int player = Integer.parseInt(parts[4]);
        long[] fill = {Long.parseLong(parts[5], 16) & 0xffffffffL};
        long block = PLAYERS + 0x1000 + 0x2000L * player;
        putInt(STATE + 0x9c, TABLES + 0x20000);
        zero(PLAYERS, 0xa000);
        zero(TABLES + 0x20000, 0x12 * 256);
        byte[] map = new byte[height * 8 * width];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int a = y * 8 * width + x * 4;
                int b = a + 4 * width;
                int[] r = new int[6];
                for (int i = 0; i < 6; i++) {
                    fill[0] = (fill[0] * 1103515245L + 12345L) & 0xffffffffL;
                    r[i] = (int) ((fill[0] >>> 16) & 0x7fff);
                }
                int owner = own ? 4 + (player & 3) : r[0] % 5 == 0 ? 0 : r[0] % 5 + 3;
                int roads = (r[1] & 3) == 0 ? (r[1] >> 2) & 0x3f : 0;
                int terrain = SEARCH_TERRAIN[r[2] % 15];
                int object = SEARCH_OBJECTS[r[3] % 28];
                int water = r[4] % 6 == 0 ? 0x80 : 0;
                int deposit = r[5] % 3 == 0 ? (r[5] >> 2) & 0xff : 0;
                if (worldTokens.contains("flat")) {
                    // The world of the verb update: lowland, rare roads and objects, a mountain block at 4..9 by 4..9, no water marks.
                    roads = (r[1] & 15) == 0 ? (r[1] >> 4) & 0x3f : 0;
                    terrain = r[2] % 16 == 0 ? SEARCH_TERRAIN[(r[2] / 16) % 15] : 0x55;
                    if (x >= 4 && x < 10 && y >= 4 && y < 10) {
                        terrain = 0xcc;
                    }
                    object = r[3] % 10 == 0 ? SEARCH_OBJECTS[(r[3] / 10) % 28] : 0;
                    water = 0;
                    deposit = 0;
                }
                if (worldTokens.contains("none")) {
                    owner = 0;
                }
                if (worldTokens.contains("enemy")) {
                    // The left half belongs to PLAYER, the right half to the next player; a third of the enemy nodes hold a building object.
                    owner = x < width / 2 ? 4 + (player & 3) : 4 + ((player + 1) & 3);
                    if (x >= width / 2 && r[3] % 3 == 0) {
                        object = 2 + (r[3] / 3) % 3;
                    }
                }
                if (worldTokens.contains("busy") && owner == 4 + (player & 3)) {
                    // A road on every node of the player: the survey finds no free node of its own.
                    roads = 1;
                }
                if (object == 1 || object == 2 || object == 3 || object == 4 || object == 0x7f) {
                    deposit = (y * width + x) % 64;
                }
                map[a] = (byte) roads;
                map[a + 1] = (byte) (owner << 5);
                map[a + 2] = (byte) terrain;
                map[a + 3] = (byte) (object | water);
                map[b] = (byte) deposit;
            }
        }
        emu.writeMemory(toAddr(MAP), empty ? new byte[map.length] : map);
        for (int slot = 0; slot < 64; slot++) {
            int type = (5 * slot + 2) % 32;
            emu.writeMemory(toAddr(TABLES + 0x20000 + 0x12L * slot + 4),
                    new byte[] {(byte) ((type << 2) | (slot & 3) | (slot % 4 == 3 ? 0x80 : 0))});
            if (worldTokens.contains("enemy")) {
                // Occupied (bit 4) with the enemy distance 3 (the two low bits): the state the survey asks of an enemy military building.
                emu.writeMemory(toAddr(TABLES + 0x20000 + 0x12L * slot + 5), new byte[] {(byte) 0x13});
                // The building's node (the dword at 0): column (5 * slot) mod width, row (3 * slot) mod height, as an offset of record A.
                putInt(TABLES + 0x20000 + 0x12L * slot, ((3L * slot) % height) * 8 * width + ((5L * slot) % width) * 4);
            }
        }
        return block;
    }

    /** The tokens of the world the verb update asks for (own, empty, flat, none, enemy, busy), joined by +; empty for the other verbs. */
    private java.util.Set<String> worldTokens = java.util.Set.of();

    /** The verb search: see the header. */
    private void search(String rest) throws Exception {
        String[] parts = rest.split(":");
        int klass = Integer.parseInt(parts[2]);
        String[] xy = parts[3].split(",");
        int player = Integer.parseInt(parts[4]);
        long block = searchWorld(parts, false, false);
        putWord(block, player);
        putWord(block + 0xfc, Integer.parseInt(xy[0]));
        putWord(block + 0xfe, Integer.parseInt(xy[1]));
        emu.writeMemory(toAddr(block + 0x101), new byte[] {(byte) klass});
        for (int k = 0; k < 4; k++) {
            for (int i = 0; i < 44; i++) {
                putWord(block + 0x1dc + 0x58L * k + 2L * i, 0x1000 * (k + 1) + i);
            }
        }
        putInt(REGISTERS + 0x30, block);
        call(0x478f2b);
        StringBuilder out = new StringBuilder("EMU search in=" + rest.toUpperCase());
        for (int k = 0; k < 4; k++) {
            out.append(" a").append(k).append("=");
            for (int i = 0; i < 44; i++) {
                out.append(i == 0 ? "" : ",").append(Integer.toHexString(getWord(block + 0x1dc + 0x58L * k + 2L * i)));
            }
        }
        out.append(" table=");
        for (byte v : emu.readMemory(toAddr(0x479213), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        println(out.toString());
    }

    /** The verb actions: see the header. */
    private void actions(String rest) throws Exception {
        String[] parts = rest.split(":");
        int klass = Integer.parseInt(parts[2]);
        int player = Integer.parseInt(parts[4]);
        long block = searchWorld(parts, parts.length > 6 && parts[6].equalsIgnoreCase("empty"), false);
        putWord(block, player);
        emu.writeMemory(toAddr(block + 0x101), new byte[] {(byte) klass});
        putInt(REGISTERS + 0x30, block);
        for (String node : parts[3].split(";")) {
            String[] xy = node.split(",");
            putWord(block + 0xfc, Integer.parseInt(xy[0]));
            putWord(block + 0xfe, Integer.parseInt(xy[1]));
            call(0x478f2b);
            call(0x4754b0);
        }
        StringBuilder out = new StringBuilder("EMU actions in=" + rest.toUpperCase());
        for (int goal = 0x1a; goal <= 0x22; goal++) {
            out.append(" g").append(goal).append("=");
            for (byte v : emu.readMemory(toAddr(block + 0x434 + 48L * goal), 48)) {
                out.append(String.format("%02X", v & 0xff));
            }
        }
        out.append(" table=");
        for (byte v : emu.readMemory(toAddr(0x479213), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        println(out.toString());
    }

    /** The verb choose: see the header. */
    private void choose(String rest) throws Exception {
        String[] parts = rest.split(":");
        int klass = Integer.parseInt(parts[2]);
        int player = Integer.parseInt(parts[4]);
        long block = searchWorld(parts, parts[6].equalsIgnoreCase("empty"), parts[6].equalsIgnoreCase("own"));
        String[] fields = parts[8].split(",");
        putWord(block, player);
        emu.writeMemory(toAddr(block + 0x101), new byte[] {(byte) klass});
        putWord(block + 0x368, Integer.parseInt(fields[0], 16));
        putWord(block + 0x3ac, Integer.parseInt(fields[1], 16));
        emu.writeMemory(toAddr(block + 0x162), new byte[] {(byte) Integer.parseInt(fields[2], 16)});
        putInt(REGISTERS + 0x30, block);
        long[] words = {parts.length > 10 ? Long.parseLong(parts[9], 16) & 0xffffffffL : 0};
        for (String node : parts[3].split(";")) {
            String[] xy = node.split(",");
            putWord(block + 0xfc, Integer.parseInt(xy[0]));
            putWord(block + 0xfe, Integer.parseInt(xy[1]));
            if (parts.length > 10) {
                // The words of the four arrays come from the generator of the verb search (seed PARTS[9], hexadecimal), each draw mod PARTS[10]
                // (hexadecimal), array by array; the searches do not run.
                for (int i = 0; i < 4 * 44; i++) {
                    words[0] = (words[0] * 1103515245L + 12345L) & 0xffffffffL;
                    putWord(block + 0x1dc + 2L * i, (int) (((words[0] >>> 16) & 0x7fff) % Long.parseLong(parts[10], 16)));
                }
                if (parts.length > 11) {
                    for (String set : parts[11].split(";")) {
                        String[] at = set.split("[.=]");
                        putWord(block + 0x1dc + 0x58L * Integer.parseInt(at[0], 16) + Integer.parseInt(at[1], 16), Integer.parseInt(at[2], 16));
                    }
                }
            } else {
                // The class dispatch (0x479011 to 0x479040) compares the byte of the register +0x14 for the classes 3 and 2 and its word for 4, 1,
                // and 5, and the byte store at 0x47900e leaves the high byte as the last routine left it: the verb clears the register, as a
                // caller that leaves a zero high byte does.
                putInt(REGISTERS + 0x14, 0);
                call(0x478f2b);
            }
            // The searches use the register +8, so the mask goes in after them.
            putInt(REGISTERS + 0x8, Long.parseLong(parts[7], 16));
            call(0x47619e);
        }
        StringBuilder out = new StringBuilder("EMU choose in=" + rest.toUpperCase());
        for (int k = 0; k < 4; k++) {
            out.append(" a").append(k).append("=");
            for (int i = 0; i < 44; i++) {
                out.append(i == 0 ? "" : ",").append(Integer.toHexString(getWord(block + 0x1dc + 0x58L * k + 2L * i)));
            }
        }
        for (int goal = 0; goal <= 25; goal++) {
            out.append(" g").append(goal).append("=");
            for (byte v : emu.readMemory(toAddr(block + 0x434 + 48L * goal), 48)) {
                out.append(String.format("%02X", v & 0xff));
            }
        }
        out.append(" table=");
        for (byte v : emu.readMemory(toAddr(0x479213), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        println(out.toString());
    }

    /**
     * update:N:S0,S1,S2:CHAR:RNG:PLAYER:FILL:MODE:BYTES:F368,F3AC,F162:CALLS runs the whole survey Ai_UpdatePlayer (0x474da3) CALLS times in a
     * row for PLAYER on the world of the verb search (MODE: tokens joined by +: own, empty, flat, none, enemy; flat gives lowland with rare
     * roads and objects and a mountain block, none gives every node no owner, enemy gives the left half to PLAYER and the right half to the
     * next player with building objects and occupied military buildings). CHAR (decimal, 0 for none) runs the character routine 0x420ba0 on
     * the block first. RNG (hexadecimal) is the generator at the start. BYTES is B2/B3 or B2/B3/R14 (hexadecimal): the block's byte 2 and byte
     * 3 and, optionally, the register +0x14 before each call. One line per call lists the node the survey passed to the searches (node=,
     * - for none), the evaluator's node state and site (eval=), byte 3 of the block, and the generator (rng=); the last line lists the
     * counter arrays, the goal lists 0 to 34, and the constants of the map.
     */
    private void update(String rest) throws Exception {
        String[] parts = rest.split(":");
        int character = Integer.parseInt(parts[2]);
        int[] rng = words(parts[3]);
        int player = Integer.parseInt(parts[4]);
        worldTokens = java.util.Set.of(parts[6].toLowerCase().split("\\+"));
        long block = searchWorld(parts, worldTokens.contains("empty"), worldTokens.contains("own"));
        String[] bytes = parts[7].split("/");
        String[] fields = parts[8].split(",");
        int calls = Integer.parseInt(parts[9]);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putWord(block, player);
        putInt(REGISTERS + 0x30, block);
        if (character > 0) {
            putWord(REGISTERS + 8, character);
            call(0x420ba0);
        }
        putInt(REGISTERS + 0x30, block);
        emu.writeMemory(toAddr(block + 2), new byte[] {(byte) Integer.parseInt(bytes[0], 16)});
        emu.writeMemory(toAddr(block + 3), new byte[] {(byte) Integer.parseInt(bytes[1], 16)});
        putWord(block + 0x368, Integer.parseInt(fields[0], 16));
        putWord(block + 0x3ac, Integer.parseInt(fields[1], 16));
        emu.writeMemory(toAddr(block + 0x162), new byte[] {(byte) Integer.parseInt(fields[2], 16)});
        for (int call = 1; call <= calls; call++) {
            putWord(block + 0xfc, 0xffff);
            putWord(block + 0xfe, 0xffff);
            putWord(STATE + RNG_0, rng[0]);
            putWord(STATE + RNG_1, rng[1]);
            putWord(STATE + RNG_2, rng[2]);
            putInt(REGISTERS + 0x14, bytes.length > 2 ? Long.parseLong(bytes[2], 16) : 0);
            call(0x474da3);
            rng[0] = getWord(STATE + RNG_0);
            rng[1] = getWord(STATE + RNG_1);
            rng[2] = getWord(STATE + RNG_2);
            int x = getWord(block + 0xfc);
            int y = getWord(block + 0xfe);
            byte[] eval = emu.readMemory(toAddr(block + 0x100), 2);
            println("EMU update in=" + rest.toUpperCase() + " call=" + call + " node="
                    + (x == 0xffff ? "-" : x + "," + y) + " eval=" + (eval[0] & 0xff) + "." + (eval[1] & 0xff) + " byte3="
                    + Integer.toHexString(emu.readMemory(toAddr(block + 3), 1)[0] & 0xff) + " rng=" + hex4(rng[0]) + ","
                    + hex4(rng[1]) + "," + hex4(rng[2]));
        }
        StringBuilder out = new StringBuilder("EMU update in=" + rest.toUpperCase() + " final=1");
        for (int k = 0; k < 4; k++) {
            out.append(" a").append(k).append("=");
            for (int i = 0; i < 44; i++) {
                out.append(i == 0 ? "" : ",").append(Integer.toHexString(getWord(block + 0x1dc + 0x58L * k + 2L * i)));
            }
        }
        for (int goal = 0; goal <= 34; goal++) {
            out.append(" g").append(goal).append("=");
            for (byte v : emu.readMemory(toAddr(block + 0x434 + 48L * goal), 48)) {
                out.append(String.format("%02X", v & 0xff));
            }
        }
        out.append(" table=");
        for (byte v : emu.readMemory(toAddr(0x479213), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        out.append(" sizes=");
        for (byte v : emu.readMemory(toAddr(OBJECT_SIZES), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        out.append(" map=").append(Long.toHexString(getInt(STATE))).append(",").append(getWord(STATE + 0x30)).append(",")
                .append(Integer.toHexString(getWord(STATE + 0x36))).append(",").append(Integer.toHexString(getWord(STATE + 0x3a)))
                .append(",").append(Long.toHexString(getInt(STATE + 0x3c))).append(",").append(getWord(STATE + 0x21c));
        println(out.toString());
    }

    /**
     * entry:SETS runs the build task's entry 0x469a7a for player 1's block on the mini world with the words SETS (as the verb needs). The placement
     * 0x46d832 (p) and the survey 0x474da3 (s) are recorded and skipped. It prints the call (call=p:GOAL with the state's word +0x27a, call=s, or - for
     * none), the 25 words +0x3d0 on after the run (n=), and every other word of the block's first 0x900 bytes that the run changed (d=OFF=VALUE;...).
     */
    private void entry(String rest) throws Exception {
        miniWorld("");
        long block = miniBlock(1);
        if (!rest.isEmpty() && !rest.equals("-")) {
            for (String item : rest.split(";")) {
                String[] p = item.split("=");
                if (p[0].endsWith("/d")) {
                    putInt(block + Long.parseLong(p[0].substring(0, p[0].length() - 2), 16), Long.parseLong(p[1], 16));
                } else {
                    putWord(block + Long.parseLong(p[0], 16), Integer.parseInt(p[1], 16));
                }
            }
        }
        int[] before = new int[0x480];
        for (int i = 0; i < before.length; i++) {
            before[i] = getWord(block + 2L * i);
        }
        putInt(REGISTERS + 0x30, block);
        putWord(STATE + 0x27a, 0xffff);
        String[] call = {"-"};
        runHooked(0x469a7a, pc -> {
            try {
                call[0] = pc == 0x474da3 ? "s" : "p:" + getWord(STATE + 0x27a);
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x46d832, 0x474da3);
        StringBuilder diff = new StringBuilder();
        for (int i = 0; i < before.length; i++) {
            int now = getWord(block + 2L * i);
            if (now != before[i] && (i < 0x3d0 / 2 || i >= 0x434 / 2 || (i >= 0x402 / 2 && i < 0x434 / 2))) {
                diff.append(diff.length() == 0 ? "" : ";").append(Integer.toHexString(2 * i)).append("=").append(Integer.toHexString(now));
            }
        }
        println("EMU entry in=" + rest.toUpperCase() + " call=" + call[0] + " n=" + wordsAt(block + 0x3d0, 25) + " d=" + diff);
    }

    /**
     * place:N:S0,S1,S2:CHAR:-:PLAYER:FILL:MODE:BYTES:F368,F3AC,F162:SETS:LISTS:OUTCOMES:GOAL runs the placement 0x46d832 once for PLAYER on the world of
     * the verb update (the same first nine parts; the fourth is unused) with the word +0x27a of the state GOAL (decimal). SETS are OFF=VALUE words of
     * the player block (hexadecimal, separated by ;), OFF/d=VALUE a dword, or - for none. LISTS are L=SCORE,X,Y;SCORE,X,Y... (hexadecimal score,
     * decimal node) separated by /: the entries from entry 0 of the goal list L (decimal). The game's own routines the placement calls are recorded
     * and skipped: Building_Place 0x449a63 (b), Flag_Place 0x4422c5 (f), the geologist's request 0x42bdab (g), the road search 0x46e00b (r), Flag_TakeDown
     * 0x462153 (d), Building_Remove 0x4617fd (k), and the follow-up 0x4655d4 (a). OUTCOMES is a string of o and f, one for each call of r or a in
     * order (f sets the sign flag the routine's caller tests); a call past the string takes o. It prints one line for each recorded call (the
     * name, the registers +0 and +0x14, the node +0xfc,+0xfe, the evaluator's bytes, the state's word +0x27a, byte 3, and the words +0x1b8, +0x1a4,
     * +0x1ba, +0x19c, +0x19e, +0x1a8) and a last line with the goal lists 0 to 25 and the state's words +0x24a, +0x24c, +0x27a.
     */
    private void place(String rest) throws Exception {
        String[] parts = rest.split(":");
        int character = Integer.parseInt(parts[2]);
        int player = Integer.parseInt(parts[4]);
        worldTokens = java.util.Set.of(parts[6].toLowerCase().split("\\+"));
        long block = searchWorld(parts, worldTokens.contains("empty"), worldTokens.contains("own"));
        String[] bytes = parts[7].split("/");
        String[] fields = parts[8].split(",");
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putWord(block, player);
        putInt(REGISTERS + 0x30, block);
        if (character > 0) {
            putWord(REGISTERS + 8, character);
            call(0x420ba0);
        }
        putInt(REGISTERS + 0x30, block);
        emu.writeMemory(toAddr(block + 2), new byte[] {(byte) Integer.parseInt(bytes[0], 16)});
        emu.writeMemory(toAddr(block + 3), new byte[] {(byte) Integer.parseInt(bytes[1], 16)});
        putWord(block + 0x368, Integer.parseInt(fields[0], 16));
        putWord(block + 0x3ac, Integer.parseInt(fields[1], 16));
        emu.writeMemory(toAddr(block + 0x162), new byte[] {(byte) Integer.parseInt(fields[2], 16)});
        if (!parts[9].equals("-")) {
            for (String item : parts[9].split(";")) {
                String[] p = item.split("=");
                if (p[0].endsWith("/d")) {
                    putInt(block + Long.parseLong(p[0].substring(0, p[0].length() - 2), 16), Long.parseLong(p[1], 16));
                } else {
                    putWord(block + Long.parseLong(p[0], 16), Integer.parseInt(p[1], 16));
                }
            }
        }
        if (!parts[10].equals("-")) {
            for (String list : parts[10].split("/")) {
                String[] p = list.split("=");
                String[] entries = p[1].split(";");
                for (int e = 0; e < entries.length; e++) {
                    String[] v = entries[e].split(",");
                    long at = block + 0x434 + 48L * Integer.parseInt(p[0]) + 6L * e;
                    putWord(at, Integer.parseInt(v[0], 16));
                    putInt(at + 2, ((long) Integer.parseInt(v[2]) << 16) | Integer.parseInt(v[1]));
                }
            }
        }
        String outcomes = parts[11].equals("-") ? "" : parts[11];
        putWord(STATE + 0x27a, Integer.parseInt(parts[12]));
        putInt(REGISTERS + 0x30, block);
        java.util.Map<Long, String> names = java.util.Map.of(0x449a63L, "b", 0x4422c5L, "f", 0x42bdabL, "g", 0x46e00bL, "r", 0x462153L, "d",
                0x4617fdL, "k", 0x4655d4L, "a");
        int[] seen = {0};
        StringBuilder lines = new StringBuilder();
        runHooked(0x46d832, pc -> {
            try {
                String name = names.get(pc);
                if (name.equals("r") || name.equals("a")) {
                    boolean fail = seen[0] < outcomes.length() && outcomes.charAt(seen[0]) == 'f';
                    seen[0]++;
                    emu.writeRegister("SF", fail ? 1 : 0);
                }
                byte[] eval = emu.readMemory(toAddr(block + 0x100), 2);
                lines.append("EMU place in=").append(rest.toUpperCase()).append(" call=").append(name).append(" r0=")
                        .append(Long.toHexString(getInt(REGISTERS))).append(" r14=").append(Long.toHexString(getInt(REGISTERS + 0x14)))
                        .append(" node=").append(getWord(block + 0xfc)).append(",").append(getWord(block + 0xfe)).append(" eval=")
                        .append(eval[0] & 0xff).append(".").append(eval[1] & 0xff).append(" goal=").append(getWord(STATE + 0x27a))
                        .append(" byte3=").append(Integer.toHexString(emu.readMemory(toAddr(block + 3), 1)[0] & 0xff)).append(" w=")
                        .append(hex4(getWord(block + 0x1b8))).append(",").append(hex4(getWord(block + 0x1a4))).append(",")
                        .append(hex4(getWord(block + 0x1ba))).append(",").append(hex4(getWord(block + 0x19c))).append(",")
                        .append(hex4(getWord(block + 0x19e))).append(",").append(hex4(getWord(block + 0x1a8))).append("\n");
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }, 0x449a63, 0x4422c5, 0x42bdab, 0x46e00b, 0x462153, 0x4617fd, 0x4655d4);
        for (String line : lines.toString().split("\n")) {
            if (!line.isEmpty()) {
                println(line);
            }
        }
        StringBuilder out = new StringBuilder("EMU place in=" + rest.toUpperCase() + " final=1");
        for (int goal = 0; goal <= 25; goal++) {
            out.append(" g").append(goal).append("=");
            for (byte v : emu.readMemory(toAddr(block + 0x434 + 48L * goal), 48)) {
                out.append(String.format("%02X", v & 0xff));
            }
        }
        out.append(" e=").append(emu.readMemory(toAddr(block + 0x100), 2)[0] & 0xff).append(".").append(emu.readMemory(toAddr(block + 0x100), 2)[1] & 0xff)
                .append("@").append(getWord(block + 0xfc)).append(",").append(getWord(block + 0xfe));
        out.append(" s=").append(hex4(getWord(STATE + 0x24a))).append(",").append(hex4(getWord(STATE + 0x24c))).append(",")
                .append(hex4(getWord(STATE + 0x27a)));
        out.append(" table=");
        for (byte v : emu.readMemory(toAddr(0x479213), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        out.append(" sizes=");
        for (byte v : emu.readMemory(toAddr(OBJECT_SIZES), 128)) {
            out.append(String.format("%02X", v & 0xff));
        }
        println(out.toString());
    }

    private Snapshot snapshot(int width, int height) throws Exception {
        Snapshot s = new Snapshot();
        s.map = emu.readMemory(toAddr(MAP), 8 * width * height).clone();
        s.settlers = emu.readMemory(toAddr(TABLES + 0x40000), 16 * 64).clone();
        s.flags = emu.readMemory(toAddr(TABLES), ITEM_SIZE * 16).clone();
        s.buildings = emu.readMemory(toAddr(getInt(STATE + 0x9c)), 0x12 * 8).clone();
        s.storage = emu.readMemory(toAddr(TABLES + 0x60000), 120).clone();
        s.stores = emu.readMemory(toAddr(TABLES + 0x60000 + 120), 120 * 7).clone();
        s.counts = hex4(getWord(STATE + 0x25e)) + "," + hex4(getWord(STATE + 0x260)) + "," + hex4(getWord(STATE + 0x262))
                + "," + Long.toHexString(getInt(STATE + RESOURCE_TOTAL));
        s.rng = hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2));
        s.own = Long.toHexString(getInt(getInt(STATE + 0x64) + 0x112));
        // The player's message slots (code byte at +0x1df4 + slot, node dword at +0x1e34 + 4 * slot): each used slot as slot:code@node.
        long block = getInt(STATE + 0x64);
        StringBuilder used = new StringBuilder();
        for (int slot = 0; slot < 64; slot++) {
            int code = emu.readMemory(toAddr(block + 0x1df4 + slot), 1)[0] & 0xff;
            if (code != 0) {
                used.append(used.length() == 0 ? "" : ";").append(slot).append(":").append(Integer.toHexString(code)).append("@")
                        .append(Long.toHexString(getInt(block + 0x1e34 + 4L * slot)));
            }
        }
        s.messages = used.toString();
        s.playerBytes = hex(block + 2, 1) + "/" + hex(block + 0x163, 1);
        s.gold = reportGold ? goldWords() : "";
        return s;
    }

    private static String chunks(String prefix, byte[] before, byte[] after, int size) {
        StringBuilder out = new StringBuilder();
        for (int i = 0; i + size <= after.length; i += size) {
            if (!java.util.Arrays.equals(java.util.Arrays.copyOfRange(before, i, i + size),
                    java.util.Arrays.copyOfRange(after, i, i + size))) {
                out.append(" ").append(prefix).append(i / size).append("=");
                for (int k = 0; k < size; k++) {
                    out.append(String.format("%02X", after[i + k] & 0xff));
                }
            }
        }
        return out.toString();
    }

    /** The difference of two snapshots as the removal lines print it; only the flag, object, and link bytes of the map. */
    private String difference(Snapshot before, Snapshot after, int width, int height) {
        StringBuilder line = new StringBuilder();
        StringBuilder map = new StringBuilder();
        for (int ty = 0; ty < height; ty++) {
            for (int tx = 0; tx < width; tx++) {
                int a = ty * 8 * width + tx * 4;
                int b = a + 4 * width;
                StringBuilder diff = new StringBuilder();
                for (int i : new int[] {0, 3, 4, 5}) {
                    int at = (i < 4 ? a : b) + (i & 3);
                    if (after.map[at] != before.map[at]) {
                        diff.append("/").append(i).append("=").append(String.format("%02X>%02X", before.map[at] & 0xff,
                                after.map[at] & 0xff));
                    }
                }
                if (diff.length() > 0) {
                    map.append(map.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                            .append(diff.substring(1));
                }
            }
        }
        if (map.length() > 0) {
            line.append(" m=").append(map);
        }
        // h= lists the nodes whose height (the low five bits of byte 1 of record A) changed, as x,y:old>new in decimal: the ground
        // a digger levels.
        StringBuilder heights = new StringBuilder();
        for (int ty = 0; ty < height; ty++) {
            for (int tx = 0; tx < width; tx++) {
                int at = ty * 8 * width + tx * 4 + 1;
                int was = before.map[at] & 0x1f;
                int is = after.map[at] & 0x1f;
                if (was != is) {
                    heights.append(heights.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                            .append(was).append(">").append(is);
                }
            }
        }
        if (heights.length() > 0) {
            line.append(" h=").append(heights);
        }
        // o= lists the nodes whose owner (the top three bits of byte 1 of record A, 0 for nobody, 4 to 7 for the players 0 to 3)
        // changed, as x,y:old>new in decimal: the territory update of a military building's removal.
        StringBuilder owners = new StringBuilder();
        for (int ty = 0; ty < height; ty++) {
            for (int tx = 0; tx < width; tx++) {
                int at = ty * 8 * width + tx * 4 + 1;
                int was = (before.map[at] & 0xe0) >> 5;
                int is = (after.map[at] & 0xe0) >> 5;
                if (was != is) {
                    owners.append(owners.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                            .append(was).append(">").append(is);
                }
            }
        }
        if (owners.length() > 0) {
            line.append(" o=").append(owners);
        }
        line.append(chunks("s", before.settlers, after.settlers, 16));
        line.append(chunks("f", before.flags, after.flags, ITEM_SIZE));
        line.append(chunks("b", before.buildings, after.buildings, 0x12));
        if (!java.util.Arrays.equals(before.storage, after.storage)) {
            line.append(" st=");
            for (byte v : after.storage) {
                line.append(String.format("%02X", v & 0xff));
            }
        }
        // st1= to st7= the storage items of the slots 1 to 7 (a storehouse's), each whole, where it changed.
        for (int k = 0; k < 7; k++) {
            byte[] was = java.util.Arrays.copyOfRange(before.stores, 120 * k, 120 * k + 120);
            byte[] is = java.util.Arrays.copyOfRange(after.stores, 120 * k, 120 * k + 120);
            if (!java.util.Arrays.equals(was, is)) {
                line.append(" st").append(k + 1).append("=");
                for (byte v : is) {
                    line.append(String.format("%02X", v & 0xff));
                }
            }
        }
        if (!before.counts.equals(after.counts)) {
            line.append(" c=").append(after.counts);
        }
        if (!before.rng.equals(after.rng)) {
            line.append(" rng=").append(after.rng);
        }
        // own= the nodes player 0 owns (word +0x112 of the player block), in hexadecimal, where the count moved.
        if (!before.own.equals(after.own)) {
            line.append(" own=").append(after.own);
        }
        // msg= the used message slots and pl= the player's bytes +0x2 and +0x163, where they changed (the verb mine).
        if (reportMessages && !before.messages.equals(after.messages)) {
            line.append(" msg=").append(after.messages.isEmpty() ? "-" : after.messages);
        }
        if (reportMessages && !before.playerBytes.equals(after.playerBytes)) {
            line.append(" pl=").append(after.playerBytes);
        }
        if (reportGold && !before.gold.equals(after.gold)) {
            line.append(" gm=").append(after.gold);
        }
        return line.toString();
    }

    /** The click e@x,y,T of remove: a second party's building as the mission verb places it, the party set up before its first. */
    private void placeEnemy(int x, int y, int type, int width, int height) throws Exception {
        long player0 = PLAYERS + 0x1000;
        long player1 = PLAYERS + 0x3000;
        if ((emu.readMemory(toAddr(player1 + 2), 1)[0] & 1) == 0) {
            long layer = getInt(STATE + MAP_BUFFER);
            int bits = getWord(STATE + 0x30);
            int[][] around = {{0, 0}, {1, 0}, {1, 1}, {0, 1}, {-1, 0}, {-1, -1}, {0, -1}};
            for (int[] step : around) {
                int nx = (x + step[0] + width) % width;
                int ny = (y + step[1] + height) % height;
                long at = layer + (((long) ny << bits) + nx) * 4 + 1;
                int old = emu.readMemory(toAddr(at), 1)[0] & 0xff;
                emu.writeMemory(toAddr(at), new byte[] {(byte) ((old & 0x1f) | 0xa0)});
            }
            emu.writeMemory(toAddr(player1 + 2), new byte[] {(byte) (emu.readMemory(toAddr(player1 + 2), 1)[0] | 1)});
            putWord(player1, 1);
            putInt(player1 + 0x112, 7);
            putInt(player1 + 0x116, 0x1d);
            putInt(player1 + 0x11a, 0);
            putInt(player1 - 4, 0x44444444L);
        }
        putInt(REGISTERS + 0x30, player1);
        putWord(player1 + 0xfc, x);
        putWord(player1 + 0xfe, y);
        putWord(STATE + 0x27a, type);
        call(0x44b6e6);
        call(0x41f2d2);
        putInt(REGISTERS + 0x30, player0);
    }

    /** The item of the building the last standHut stood. */
    private long lastHut;

    /** A finished building of the type T north-west of the flag fx,fy, with the marks the castle leaves as wood does. */
    private void standHut(String label, int width, int height, int fx, int fy, int type) throws Exception {
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long node = ((((long) ((fy - 1) & (height - 1))) << bits) + ((fx - 1) & (width - 1))) * 4;
        long fnode = (((long) fy << bits) + fx) * 4;
        int flagSlot = getWord(layerA + layerB + fnode);
        long flag = TABLES + (long) ITEM_SIZE * flagSlot;
        putInt(REGISTERS + 0x20, 0);
        call(0x45da8f);
        int slot = getWord(REGISTERS + 0x1c);
        long item = getInt(REGISTERS + 0x24);
        lastHut = item;
        emu.writeMemory(toAddr(item), new byte[0x12]);
        putInt(item, node);
        emu.writeMemory(toAddr(item + 4), new byte[] {(byte) (type << 2)});
        putWord(item + 6, flagSlot);
        putInt(flag + 0x34, item);
        emu.writeMemory(toAddr(flag + 4), new byte[] {(byte) (emu.readMemory(toAddr(flag + 4), 1)[0] | 0x40)});
        putWord(layerA + layerB + node, slot);
        markBuilding(type, item, flag, layerA + node + 3);
        emu.writeMemory(toAddr(layerA + node), new byte[] {(byte) (emu.readMemory(toAddr(layerA + node), 1)[0] | 0x42)});
        emu.writeMemory(toAddr(layerA + fnode),
                new byte[] {(byte) (emu.readMemory(toAddr(layerA + fnode), 1)[0] | 0x10)});
        println("EMU " + label + " hut slot=" + slot + " flagslot=" + flagSlot + " item=" + hex(item, 0x12));
    }

    /**
     * The scenario setting "stores" in the mini world of the verbs census, settings, recruit, review, needs, and distribute: each entry
     * becomes a storage item of the storage table, from slot 26 on, with its owner (the third number of the head X,Y,PLAYER, 0 by default), its
     * stock, and its switch byte. The mini world holds no settlers, flags, or map for a storehouse, so the waiting settlers, the flag bits, and the keeper
     * are not stood. The slot is marked in the table's bitmap where the verb set one up, and the in-use count (+0x266) follows.
     */
    private void standMiniStores() throws Exception {
        flagStoresApplied = true;
        if (storesSetting.isEmpty()) {
            return;
        }
        long bitmap = getInt(STATE + 0xf4);
        int n = 0;
        for (String entry : storesSetting.split(";")) {
            String[] fields = (entry + "///").split("/", -1);
            if (fields[0].startsWith("@")) {
                throw new IllegalArgumentException("the verb does not apply the stores entry " + entry);
            }
            String[] head = fields[0].split(",");
            int slot = 26 + n++;
            long at = MINI_STORAGES + 0x78L * slot;
            emu.writeMemory(toAddr(at), new byte[0x78]);
            emu.writeMemory(toAddr(at), new byte[] {(byte) (head.length > 2 ? Integer.parseInt(head[2]) : 0)});
            if (!fields[1].isEmpty()) {
                putStock(at, fields[1]);
            }
            if (!fields[3].isEmpty()) {
                emu.writeMemory(toAddr(at + 1), new byte[] {(byte) switchBytes(fields[3])[2]});
            }
            if (bitmap != 0) {
                emu.writeMemory(toAddr(bitmap + slot / 8), new byte[] {(byte) (emu.readMemory(toAddr(bitmap + slot / 8), 1)[0] | (0x80 >> (slot % 8)))});
                putWord(STATE + 0x266, Math.max(getWord(STATE + 0x266), slot + 1));
            }
            println("EMU stores mini slot=" + slot + " item=" + hex(at, 0x78));
        }
    }

    /** The storehouse's building type (0xa), whose handler is 0x42ecc7. */
    private static final int STOREHOUSE = 10;

    /** The word of a player block that counts the settlers of a job (the knights' counts lie at -0xe, as the capture's cnt= lists). */
    private static long jobCount(long player, int job) {
        return player + 2L * job - 0x3a;
    }

    /** Whether the slot's bit is set in a table's bitmap (the allocators set the bits from the most significant down). */
    private boolean slotUsed(long bitmap, int slot) throws Exception {
        return (emu.readMemory(toAddr(bitmap + slot / 8), 1)[0] & (0x80 >> (slot % 8))) != 0;
    }

    /** Takes a slot of the settler table as the placement does (0x45e121) and writes a settler of a job at a node in a state. */
    private int newSettler(int job, int owner, long node, int state, int mode) throws Exception {
        putInt(REGISTERS + 0x20, 0);
        call(0x45e121);
        int slot = getWord(REGISTERS + 0x1c);
        long settler = TABLES + 0x40000 + 16L * slot;
        byte[] bytes = new byte[16];
        bytes[0] = (byte) ((job << 2) + owner);
        bytes[4] = (byte) node;
        bytes[5] = (byte) (node >> 8);
        bytes[6] = (byte) (node >> 16);
        bytes[7] = (byte) (node >> 24);
        bytes[10] = (byte) state;
        bytes[11] = (byte) mode;
        bytes[15] = (byte) state;
        emu.writeMemory(toAddr(settler), bytes);
        return slot;
    }

    /** The three hexadecimal parts FLAG42.FLAG44.ITEM1 of the SWITCHES field of a stores entry. */
    private static int[] switchBytes(String text) {
        String[] parts = text.split("\\.");
        if (parts.length != 3) {
            throw new IllegalArgumentException("the switches " + text + " are not FLAG42.FLAG44.ITEM1");
        }
        int[] bytes = new int[3];
        for (int i = 0; i < 3; i++) {
            bytes[i] = Integer.parseInt(parts[i], 16);
        }
        return bytes;
    }

    /** Writes the word of a stock entry ENTRY=COUNT of a stores entry at 6 + 2 * ENTRY of the storage item. */
    private void putStock(long item, String text) throws Exception {
        for (String stock : text.split("\\+")) {
            String[] pair = stock.split("=");
            putWord(item + 6 + 2L * Integer.parseInt(pair[0]), Integer.parseInt(pair[1]));
        }
    }

    /** Stands the storages the scenario setting "stores" names: the entries that name a flag (existing false) or a building (true). */
    private void standStores(boolean existing) throws Exception {
        if (existing) {
            nodeStoresApplied = true;
        } else {
            flagStoresApplied = true;
        }
        if (storesSetting.isEmpty()) {
            return;
        }
        for (String entry : storesSetting.split(";")) {
            String[] fields = (entry + "///").split("/", -1);
            if (fields[0].startsWith("@") == existing) {
                standStore(fields);
            }
        }
        putInt(REGISTERS + 0x30, PLAYERS + 0x1000);
    }

    /**
     * Stands one storage: FLAG is X,Y[,PLAYER], the flag of a new finished storehouse (the building stands north-west of it, the flag button of
     * player 0 puts the flag where none stands), @X,Y is the node of a finished building that becomes a storage with no keeper (the castle of
     * a second party). The first turn of the storehouse's handler (0x42ecc7) allocates the storage item, and the keeper's start (0x43cbac)
     * makes the keeper; a waiting settler enters the item as a settler of a returning job does (0x43cd06, 0x43cc5f for job 21) and takes its
     * turn in state 1 (0x438eeb), which lists it. STOCK is ENTRY=COUNT+... (the word at 6 + 2 * ENTRY of the item), WAITING JOB=COUNT+..., and
     * SWITCHES is FLAG42.FLAG44.ITEM1 in hexadecimal (the flag's bytes +0x42 and +0x44 and the item's byte 1). With the table full, the handler
     * allocates no item and the line says storage=none.
     */
    private void standStore(String[] fields) throws Exception {
        boolean at = fields[0].startsWith("@");
        String[] head = (at ? fields[0].substring(1) : fields[0]).split(",");
        int x = Integer.parseInt(head[0]);
        int y = Integer.parseInt(head[1]);
        int width = getWord(STATE + 0x32) + 1;
        int height = getWord(STATE + 0x34) + 1;
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long detail = layerA + layerB;
        long mask = getInt(STATE);
        putInt(REGISTERS + 0x20, RECORD);
        putInt(REGISTERS + 0x30, PLAYERS + 0x1000);
        long node;
        long item;
        int owner;
        long flag;
        int buildingSlot;
        if (at) {
            node = (((long) y << bits) + x) * 4;
            buildingSlot = getWord(detail + node);
            item = TABLES + 0x20000 + 0x12L * buildingSlot;
            owner = emu.readMemory(toAddr(item + 4), 1)[0] & 3;
            flag = TABLES + (long) ITEM_SIZE * getWord(item + 6);
        } else {
            owner = head.length > 2 ? Integer.parseInt(head[2]) : 0;
            long fnode = (((long) y << bits) + x) * 4;
            putFlags(x + "," + y);
            // The flag button is player 0's: the flag takes the owner bits (the top three bits of byte 1) of the node it stands on.
            if (((emu.readMemory(toAddr(layerA + fnode + 1), 1)[0] & 0xff) >> 5) != 4 + owner) {
                throw new IllegalStateException("the flag at " + x + "," + y + " is not player " + owner + "'s");
            }
            putInt(REGISTERS + 0x20, RECORD);
            int flagSlot = getWord(detail + fnode);
            if (!slotUsed(getInt(STATE + 0xa4), flagSlot)) {
                throw new IllegalStateException("no flag at " + x + "," + y);
            }
            flag = TABLES + (long) ITEM_SIZE * flagSlot;
            node = ((((long) ((y - 1) & (height - 1))) << bits) + ((x - 1) & (width - 1))) * 4;
            putInt(REGISTERS + 0x20, 0);
            call(0x45da8f);
            buildingSlot = getWord(REGISTERS + 0x1c);
            item = getInt(REGISTERS + 0x24);
            emu.writeMemory(toAddr(item), new byte[0x12]);
            putInt(item, node);
            emu.writeMemory(toAddr(item + 4), new byte[] {(byte) ((STOREHOUSE << 2) | owner)});
            putWord(item + 6, flagSlot);
            putInt(flag + 0x34, item);
            emu.writeMemory(toAddr(flag + 4), new byte[] {(byte) (emu.readMemory(toAddr(flag + 4), 1)[0] | 0x40)});
            putWord(detail + node, buildingSlot);
            int code = emu.readMemory(toAddr(0x42d307L + STOREHOUSE), 1)[0] == 2 ? 3 : 2;
            emu.writeMemory(toAddr(layerA + node + 3), new byte[] {(byte) ((emu.readMemory(toAddr(layerA + node + 3), 1)[0] & 0x80) | code)});
            emu.writeMemory(toAddr(layerA + node), new byte[] {(byte) (emu.readMemory(toAddr(layerA + node), 1)[0] | 0x42)});
            emu.writeMemory(toAddr(layerA + fnode), new byte[] {(byte) (emu.readMemory(toAddr(layerA + fnode), 1)[0] | 0x10)});
        }
        long player = getInt(STATE + 0x64 + 4L * owner);
        putInt(REGISTERS + 0x2c, detail);
        String storage = "none";
        long storageItem = 0;
        int keeper = -1;
        if (at) {
            // The handler's allocation without its message: the item, its owner, building, and flag, and the building's occupied bit.
            emu.writeMemory(toAddr(item + 5), new byte[] {(byte) (emu.readMemory(toAddr(item + 5), 1)[0] & ~0x10)});
        }
        putInt(REGISTERS + 0x24, item);
        if (at) {
            putInt(REGISTERS + 0x30, item);
            putInt(REGISTERS + 0x34, STATE);
            putWord(REGISTERS + 8, buildingSlot);
            call(0x45dd1c);
            // The allocator leaves the new slot in the word +8 of the registers, and the slot limit there where it refuses.
            if (getWord(REGISTERS + 8) < getWord(STATE + 0x264)) {
                storageItem = getInt(REGISTERS + 0x24);
                int slot = getWord(REGISTERS + 8);
                emu.writeMemory(toAddr(storageItem), new byte[] {(byte) owner});
                putWord(storageItem + 4, buildingSlot);
                putWord(storageItem + 2, getWord(item + 6));
                putInt(item + 0xe, storageItem);
                putWord(item + 8, 0xffff);
                emu.writeMemory(toAddr(item + 5), new byte[] {(byte) (emu.readMemory(toAddr(item + 5), 1)[0] | 0x10)});
                storage = Integer.toString(slot);
            }
        } else {
            // The building pass keeps the slot of the building it turns in the word +8 of the registers.
            putWord(REGISTERS + 8, buildingSlot);
            call(0x42ecc7);
            if ((emu.readMemory(toAddr(item + 5), 1)[0] & 0x10) != 0) {
                storageItem = getInt(item + 0xe);
                storage = Long.toString((storageItem - getInt(STATE + 0xf0)) / 0x78);
                keeper = newSettler(0, owner, node, 4, 0xff);
                long settler = TABLES + 0x40000 + 16L * keeper;
                putWord(detail + node + 2, keeper);
                putInt(REGISTERS + 0x24, settler);
                call(0x43cbac);
                // The keeper is a carrier (job 0) that the start routine makes a castle settler (job 4); the player's count of job 0 holds him.
                putWord(jobCount(player, 0), getWord(jobCount(player, 0)) + 1);
                // The keeper stands inside: the status bit "worker inside" and the building's link to him.
                putWord(item + 10, keeper);
                emu.writeMemory(toAddr(item + 5), new byte[] {(byte) (emu.readMemory(toAddr(item + 5), 1)[0] | 0x40)});
            }
        }
        StringBuilder waiting = new StringBuilder();
        if (storageItem != 0) {
            if (!fields[3].isEmpty()) {
                int[] flagBits = switchBytes(fields[3]);
                emu.writeMemory(toAddr(flag + 0x42), new byte[] {(byte) flagBits[0]});
                emu.writeMemory(toAddr(flag + 0x44), new byte[] {(byte) flagBits[1]});
                emu.writeMemory(toAddr(storageItem + 1), new byte[] {(byte) flagBits[2]});
            }
            if (!fields[1].isEmpty()) {
                putStock(storageItem, fields[1]);
            }
            enterWaiting(fields[2], owner, node, player, waiting);
        }
        println("EMU stores stood=" + x + "," + y + " owner=" + owner + " bld=" + buildingSlot + " storage=" + storage + " item="
                + (storageItem == 0 ? "-" : hex(storageItem, 0x78)) + " flag=" + hex(flag, ITEM_SIZE) + " b=" + hex(item + 4, 14)
                + " keeper=" + (keeper < 0 ? "-" : keeper + ":" + hex(TABLES + 0x40000 + 16L * keeper, 16)) + " waiting="
                + (waiting.length() == 0 ? "-" : waiting) + " str=" + getInt(player + 0x11a));
    }

    /**
     * The waiting settlers JOB=COUNT+... of a storage whose building stands on the node: each enters as a settler of a returning job
     * does (0x43cd06, 0x43cc5f for job 21) and takes its turn in state 1 (0x438eeb), which lists it. The player's count of the job and a
     * knight's weight in its strength (the weight 1 << level of the jobs 22 to 26) follow. waiting takes a slot:job.state per settler.
     */
    private void enterWaiting(String text, int owner, long node, long player, StringBuilder waiting) throws Exception {
        if (text.isEmpty()) {
            return;
        }
        long layerA = getInt(STATE + MAP_BUFFER);
        long detail = layerA + getWord(STATE + 0x36);
        for (String group : text.split("\\+")) {
            String[] pair = group.split("=");
            int job = Integer.parseInt(pair[0]);
            for (int n = 0; n < Integer.parseInt(pair[1]); n++) {
                int slot = newSettler(job, owner, node, 4, 0xfe);
                long settler = TABLES + 0x40000 + 16L * slot;
                putWord(detail + node + 2, slot);
                putInt(REGISTERS + 0x24, settler);
                call(job == 21 ? 0x43cc5f : 0x43cd06);
                putInt(REGISTERS + 0x24, settler);
                putWord(REGISTERS + 0x1c, slot);
                putInt(REGISTERS + 0x28, layerA);
                putInt(REGISTERS + 0x2c, detail);
                call(0x42fc81);
                putWord(jobCount(player, job), getWord(jobCount(player, job)) + 1);
                if (job >= 22 && job <= 26) {
                    putInt(player + 0x11a, getInt(player + 0x11a) + (1L << (job - 22)));
                }
                waiting.append(waiting.length() == 0 ? "" : ",").append(slot).append(":").append(job).append(".")
                        .append(hex(settler + 10, 1));
            }
        }
    }

    /**
     * The scenario setting "castle": STOCK/WAITING of the storage item of player 0's castle (slot 0), written after the castle's
     * placement. STOCK sets words as a stores entry's does, and WAITING enters settlers at the castle's node. The node keeps the
     * settler word the placement left. The line "castle node=" lists the stock and the settlers.
     */
    private void fillCastle() throws Exception {
        castleApplied = true;
        if (castleSetting.isEmpty()) {
            return;
        }
        String[] fields = castleSetting.split("/", -1);
        long player = PLAYERS + 0x1000;
        long item = TABLES + 0x60000;
        long node = getInt(TABLES + 0x20000 + 0x12L * getWord(item + 4));
        long settlerWord = getInt(STATE + MAP_BUFFER) + getWord(STATE + 0x36) + node + 2;
        int kept = getWord(settlerWord);
        putInt(REGISTERS + 0x30, player);
        if (!fields[0].isEmpty()) {
            putStock(item, fields[0]);
        }
        StringBuilder waiting = new StringBuilder();
        enterWaiting(fields[1], 0, node, player, waiting);
        putWord(settlerWord, kept);
        println("EMU castle node=" + node + " item=" + hex(item, 0x78) + " waiting=" + (waiting.length() == 0 ? "-" : waiting));
        putInt(REGISTERS + 0x30, player);
        putInt(REGISTERS + 0x20, RECORD);
    }

    /**
     * remove:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS]: see the header. The huts stand before the first pass, so
     * their workers walk in the passes before AT.
     */
    protected void remove(String rest) throws Exception {
        objectPass = true;
        String[] parts = withoutCastleOff(rest.split(":"));
        String label = "remove size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        int height = size[2];
        long player = PLAYERS + 0x1000;
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                println("EMU " + label + " road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
            }
        }
        expectBoatmenWhereSet();
        putWord(STATE + PHASE, 0);
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        if (!parts[6].isEmpty()) {
            for (String hut : parts[6].split(";")) {
                String[] b = hut.split(",");
                standHut(label, width, height, Integer.parseInt(b[0]), Integer.parseInt(b[1]), Integer.parseInt(b[2]));
            }
        }
        int at = Integer.parseInt(parts[7]);
        int passes = Integer.parseInt(parts[8]);
        String[] puts = parts.length > 10 && !parts[10].isEmpty() ? parts[10].split(";") : new String[0];
        Snapshot seen = snapshot(width, height);
        println("EMU " + label + " start c=" + seen.counts + " rng=" + seen.rng + " st=" + hex(TABLES + 0x60000, 120)
                + (reportGold ? " share=" + Integer.toHexString(getWord(STATE + 0x5a)) + " gm=" + seen.gold : ""));
        // The transport priorities the flag exchange and the removal's rescan read: the 32 bytes for the goods 0 to 31.
        println("EMU " + label + " prio=" + hex(getInt(STATE + 0x64) - 0x55, 32));
        // A click written PASS=click runs before that pass instead of before AT; the clicks of a pass keep their order.
        java.util.Map<Integer, java.util.List<String>> clicksAt = new java.util.HashMap<>();
        for (String spec : parts[9].split(";")) {
            int equals = spec.indexOf('=');
            int when = equals < 0 ? at : Integer.parseInt(spec.substring(0, equals));
            clicksAt.computeIfAbsent(when, key -> new java.util.ArrayList<>()).add(spec.substring(equals + 1));
        }

        String[] sets = parts.length > 11 && !parts[11].isEmpty() ? parts[11].split(";") : new String[0];
        int clock = 0;
        for (int pass = 0; pass < passes; pass++) {
            for (String text : sets) {
                if (text.startsWith("tr@")) {
                    // Terrain written by hand into a rectangle of nodes before a pass: tr@PASS,X0,Y0,X1,Y1,VALUE (corners included,
                    // the value in decimal), the byte of both triangles of a node's tile (byte 2 of record A): a mountain for the
                    // geologist (docs/rules/geologist.md).
                    String[] ground = text.substring(3).split(",");
                    if (pass != Integer.parseInt(ground[0])) {
                        continue;
                    }
                    for (int gy = Integer.parseInt(ground[2]); gy <= Integer.parseInt(ground[4]); gy++) {
                        for (int gx = Integer.parseInt(ground[1]); gx <= Integer.parseInt(ground[3]); gx++) {
                            long terrain = layerA + ((((long) gy << bits) + gx) * 4) + 2;
                            emu.writeMemory(toAddr(terrain), new byte[] {(byte) Integer.parseInt(ground[5])});
                        }
                    }
                    continue;
                }
                if (text.startsWith("ld@")) {
                    // The deposit byte (the link byte of a flag or building node, the lake detail of a lake node) written by hand into a
                    // rectangle of nodes before a pass: ld@PASS,X0,Y0,X1,Y1,VALUE (corners included, the value in decimal: the
                    // deposit type in bits 5 to 7, the amount in bits 0 to 4). The rectangle must hold no flag, road, or building.
                    String[] deposit = text.substring(3).split(",");
                    if (pass != Integer.parseInt(deposit[0])) {
                        continue;
                    }
                    for (int dy = Integer.parseInt(deposit[2]); dy <= Integer.parseInt(deposit[4]); dy++) {
                        for (int dx = Integer.parseInt(deposit[1]); dx <= Integer.parseInt(deposit[3]); dx++) {
                            long detail = layerA + layerB + ((((long) dy << bits) + dx) * 4);
                            emu.writeMemory(toAddr(detail), new byte[] {(byte) Integer.parseInt(deposit[5])});
                        }
                    }
                    continue;
                }
                // An object code written by hand into a node's object byte before a pass, as goods does: PASS,X,Y,CODE. The form
                // d@PASS,X,Y,VALUE writes the byte 0 of the node's record B (a deposit: the type in the top three bits, the amount in the low five).
                if (text.startsWith("d@")) {
                    String[] deposit = text.substring(2).split(",");
                    if (pass == Integer.parseInt(deposit[0])) {
                        long depositAt = layerA + layerB + (((long) Integer.parseInt(deposit[2]) << bits) + Integer.parseInt(deposit[1])) * 4;
                        emu.writeMemory(toAddr(depositAt), new byte[] {(byte) Integer.parseInt(deposit[3])});
                    }
                    continue;
                }
                String[] set = text.split(",");
                if (pass != Integer.parseInt(set[0])) {
                    continue;
                }
                long setAt = layerA + (((long) Integer.parseInt(set[2]) << bits) + Integer.parseInt(set[1])) * 4 + 3;
                int kept = emu.readMemory(toAddr(setAt), 1)[0] & 0x80;
                emu.writeMemory(toAddr(setAt), new byte[] {(byte) (kept | Integer.parseInt(set[3]))});
            }
            if (clicksAt.containsKey(pass)) {
                for (String click : clicksAt.get(pass)) {
                    String kind = click.substring(0, 1);
                    String[] xy = click.substring(2).split(",");
                    int x = Integer.parseInt(xy[0]);
                    int y = Integer.parseInt(xy[1]);
                    putInt(REGISTERS + 0x30, player);
                    putInt(REGISTERS + 0x20, RECORD);
                    putInt(RECORD + 0x82, player);
                    emu.writeMemory(toAddr(RECORD), new byte[0x100]);
                    putInt(RECORD + 0x82, player);
                    if (kind.equals("v")) {
                        // v@0,0 the classification of every tile as s does, with the height the evaluator leaves (the word at +0x102 of
                        // the player), as "x,y:node/site/height".
                        StringBuilder verdicts = new StringBuilder();
                        for (int ty = 0; ty < height; ty++) {
                            for (int tx = 0; tx < width; tx++) {
                                putWord(player + 0xfc, tx);
                                putWord(player + 0xfe, ty);
                                emu.writeMemory(toAddr(player + 0x100), new byte[4]);
                                call(0x44b6e6);
                                int node = emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff;
                                if (node != 0) {
                                    verdicts.append(verdicts.length() == 0 ? "" : ";").append(tx).append(",").append(ty).append(":")
                                            .append(node).append("/").append(emu.readMemory(toAddr(player + 0x101), 1)[0] & 0xff)
                                            .append("/").append(getWord(player + 0x102));
                                }
                            }
                        }
                        println("EMU " + label + " verdicts=" + verdicts);
                        continue;
                    }
                    if (kind.equals("s")) {
                        StringBuilder classes = new StringBuilder();
                        for (int ty = 0; ty < height; ty++) {
                            for (int tx = 0; tx < width; tx++) {
                                putWord(player + 0xfc, tx);
                                putWord(player + 0xfe, ty);
                                emu.writeMemory(toAddr(player + 0x100), new byte[4]);
                                call(0x44b6e6);
                                int[] c = {emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff,
                                        emu.readMemory(toAddr(player + 0x101), 1)[0] & 0xff};
                                if (c[0] != 0) {
                                    classes.append(classes.length() == 0 ? "" : ";").append(tx).append(",").append(ty)
                                            .append(":").append(c[0]).append("/").append(c[1]);
                                }
                            }
                        }
                        println("EMU " + label + " classes=" + classes);
                        continue;
                    }
                    if (kind.equals("u")) {
                        // u@x,y,A runs the storage panel's button A on the storage whose building stands on the node x,y (pressSwitch). The
                        // line lists the item's byte 1 and the flag's bytes +0x42 and +0x44 after the click.
                        int sound = pressSwitch(player, x, y, Integer.parseInt(xy[2]));
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=" + sound + switchBytes(x, y)
                                + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("w")) {
                        // w@O,V writes the player word at +O to V, as a click of the distribution panels does (the click handlers
                        // 0x448d80 and 0x448f2e store the slider position times 0x51e): the settings the handlers read, docs/rules/distribution.md.
                        putWord(player + x, y);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=w@" + x + "," + y + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("z")) {
                        // z@V,0 writes the game state's word +0x5a to V, the share of the morale (0x2800 for each player in the game, as
                        // Map_SetGeometry 0x42195c leaves it): the verbs start no game from the start parameters, so the word is 0.
                        putWord(STATE + 0x5a, x);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=z@" + x + "," + y + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("k")) {
                        // k@G,N sets the castle storage's stock word of the good G (the word at +4 + 2 * G of the storage item) to N:
                        // a stock written by hand, as PUTS lays goods by hand, to reach a request that finds no tool.
                        putWord(TABLES + 0x60000 + 4 + 2L * x, y);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=k@" + x + "," + y + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("y")) {
                        // y@x,y,S writes the settler slot S into the worker's word (+0xa) of the building on the node x,y: a worker written by hand,
                        // to reach the direct path of the hand-out (0x42a250), which no building that asks for goods takes in a game.
                        putWord(TABLES + 0x20000 + 0x12L * getWord(layerA + layerB + (((long) y << bits) + x) * 4) + 0xa,
                                Integer.parseInt(xy[2]));
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("d")) {
                        // d@x,y,D builds a road from the flag x,y along the directions D (0 to 5), as the road verb draws one, after
                        // the flags a road needs stand: a road drawn in a pass of its own, on the nodes the territory holds then.
                        boolean built = silentRoad(width, click.substring(2));
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=" + (built ? 2 : 4)
                                + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("e")) {
                        // e@x,y,T places a second party's building of the type T (11, 21, or 22) at the node x,y, as the mission start does
                        // (the mission verb): the first one also seeds the nodes round it for player 1 and marks player 1's block. Its land
                        // and its knights arrive through the territory update the placement 0x41f2d2 ends in.
                        placeEnemy(x, y, Integer.parseInt(xy[2]), width, height);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=-1" + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("q")) {
                        // q@x,y,L a knight of player 1 of the level L (0 to 4) comes to stand on the flag x,y, in state 0x34 as an
                        // attacker of the verb capture does, and takes its turns in the passes (docs/rules/military-fight.md, "The capture").
                        attackerOnFlag(x, y, Integer.parseInt(xy[2]), width, height);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=-1" + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("h")) {
                        // h@x,y,T stands a finished building of the type T north-west of the flag x,y, as HUTS does before the first
                        // pass, but before this pass: a hut on a flag that a road reaches, which the territory lets the road reach.
                        standHut(label, width, height, x, y, Integer.parseInt(xy[2]));
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=-1" + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("x")) {
                        // x@x,y takes the building on the node x,y down with Building_Remove (0x4617fd) as the capture of a castle does, with no
                        // click handler: the handler refuses the castle. The castle's land, goods, and settlers follow as the take-down leaves them.
                        if (xy.length > 2) {
                            // x@x,y,1 sets bit 6 of byte 5 first (the worker inside, which the first settler's entry sets in a game that plays), so the
                            // castle-only steps of the take-down run; without it the bit stays clear, as the placement of this verb leaves it.
                            long mapBase = getInt(STATE + MAP_BUFFER);
                            long hutItem = TABLES + 0x20000 + 0x12L * getWord(mapBase + getWord(STATE + 0x36)
                                    + ((((long) y) << getWord(STATE + 0x30)) + x) * 4);
                            emu.writeMemory(toAddr(hutItem + 5), new byte[] {(byte) (emu.readMemory(toAddr(hutItem + 5), 1)[0] | 0x40)});
                        }
                        putInt(REGISTERS, x);
                        putInt(REGISTERS + 4, y);
                        call(0x4617fd);
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=-1" + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    putWord(player + 0xfc, x);
                    putWord(player + 0xfe, y);
                    emu.writeMemory(toAddr(player + 0x100), new byte[4]);
                    if (kind.equals("c")) {
                        call(0x44b6e6);
                        println("EMU " + label + " class@" + x + "," + y + "=" + (emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff)
                                + "/" + (emu.readMemory(toAddr(player + 0x101), 1)[0] & 0xff));
                        continue;
                    }
                    if (kind.equals("l")) {
                        // l@x,y,H sets the heights (the low five bits of byte 1 of record A) of the node x,y and its six
                        // neighbours to H: the ground a digger leaves a large site, which the building pass tests (0x42d34e) before
                        // it asks for materials. A stand-in for the digger's work, which the original gives to a settler.
                        int level = Integer.parseInt(xy[2]);
                        int heightBits = getWord(STATE + 0x30);
                        long heightLayer = getInt(STATE + MAP_BUFFER);
                        int[][] around = {{0, 0}, {1, 0}, {1, 1}, {0, 1}, {-1, 0}, {-1, -1}, {0, -1}};
                        for (int[] step : around) {
                            int nx = (x + step[0] + width) % width;
                            int ny = (y + step[1] + height) % height;
                            long heightAt = heightLayer + (((long) ny << heightBits) + nx) * 4 + 1;
                            int old = emu.readMemory(toAddr(heightAt), 1)[0] & 0xff;
                            emu.writeMemory(toAddr(heightAt), new byte[] {(byte) ((old & 0xe0) | (level & 0x1f))});
                        }

                        println("EMU " + label + " click=l@" + x + "," + y + " class=0 sound=-1 level=" + level);
                        continue;
                    }
                    if (kind.equals("a")) {
                        // a@x,y the follow-up of a placed flag, 0x4655d4, which the computer player runs after a flag it put
                        // (p@x,y puts it): a road that passes around the flag is led through it (0x465d55).
                        call(0x4655d4);
                        boolean none = emu.readRegister("SF").intValue() != 0;
                        Snapshot now = snapshot(width, height);
                        println("EMU " + label + " click=" + click + " class=0 sound=-1 " + (none ? "NONE" : "TAKEN")
                                + difference(seen, now, width, height));
                        seen = now;
                        continue;
                    }
                    if (kind.equals("b")) {
                        // b@x,y the building placement 0x449a63 with the object code 2 on the node x,y, after the check
                        // 0x44b6e6 judged it (a node state of 5, 6, or 7 is what its callers hand it). b@x,y,T places the
                        // building of the type T as the table at 0x42d307 sizes it: the type goes to +0x27a of the game state,
                        // and the object code is 2 for a small type, 3 for a large one (0x42cf9d does the same).
                        call(0x44b6e6);
                        int objectCode = 2;
                        if (xy.length > 2) {
                            int type = Integer.parseInt(xy[2]);
                            putWord(STATE + 0x27a, type);
                            objectCode = (emu.readMemory(toAddr(0x42d307L + type), 1)[0] & 0xff) == 2 ? 3 : 2;
                        }
                        putInt(REGISTERS + 0x14, objectCode);
                    }
                    // g@x,y the geologist's click: the code from 0x447d21, which reads the flag item of the node under the cursor
                    // and calls the request 0x42bdab (docs/rules/geologist.md).
                    int sound = runClick(kind.equals("f") ? 0x4615cfL : kind.equals("p") ? 0x442244L
                            : kind.equals("b") ? 0x449a63L : kind.equals("g") ? 0x447d21L : 0x462d88L);
                    Snapshot now = snapshot(width, height);
                    println("EMU " + label + " click=" + kind + "@" + x + "," + y + " class="
                            + (emu.readMemory(toAddr(player + 0x100), 1)[0] & 0xff) + " sound=" + sound
                            + difference(seen, now, width, height));
                    seen = now;
                }
            }
            for (String text : puts) {
                String[] put = text.split(",");
                if (pass != Integer.parseInt(put[0])) {
                    continue;
                }
                long target = TABLES + (long) ITEM_SIZE * Integer.parseInt(put[1]);
                int place = Integer.parseInt(put[2]);
                emu.writeMemory(toAddr(target + 0xc + place), new byte[] {(byte) Integer.parseInt(put[3])});
                putWord(target + 0x14 + 2 * place, Integer.parseInt(put[4]));
                emu.writeMemory(toAddr(target + 4), new byte[] {(byte) (emu.readMemory(toAddr(target + 4), 1)[0] | 0x80)});
            }
            clock += 8;
            int phase = simulationPass(clock);
            afterPass(pass, clock);
            Snapshot now = snapshot(width, height);
            println("EMU " + label + " pass=" + pass + " phase=" + phase + " clock=" + clock + difference(seen, now, width, height));
            seen = now;
        }
    }

    /**
     * The click q of the verb remove: marks player 1 in the game with the counts and settings the second party starts with (secondParty),
     * without land or buildings, takes the knights out of the building north-west of the flag x,y, as the verb capture does with its
     * target, marks it as attacked (bit 0 of byte 12, which the launch sets at 0x44b279), and stands a knight of player 1 on that flag in
     * state 0x34.
     */
    private void attackerOnFlag(int x, int y, int level, int width, int height) throws Exception {
        long player1 = PLAYERS + 0x3000;
        emu.writeMemory(toAddr(player1 + 2), new byte[] {(byte) (emu.readMemory(toAddr(player1 + 2), 1)[0] | 1)});
        putWord(player1, 1);
        putInt(player1 + 0x112, 7);
        putInt(player1 + 0x116, 0x1d);
        putInt(player1 - 4, 0x44444444L);
        // The weight table that the capture (0x4305c8) reads, as the verb capture points the state at it.
        putInt(STATE + 0xdc, 0x41e615L);
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long building = ((((long) (y + height - 1) % height) << bits) + (x + width - 1) % width) * 4;
        long item = TABLES + 0x20000 + 0x12L * getWord(layerA + layerB + building);
        trimKnights(item, 0, false);
        emu.writeMemory(toAddr(item + 0xc), new byte[] {(byte) (emu.readMemory(toAddr(item + 0xc), 1)[0] | 1)});
        long flag = (((long) y << bits) + x) * 4;
        putWord(layerA + layerB + flag + 2, newKnight(1, level, flag, 0, 0, 0x34));
    }

    /** home:N:SEED:L:cx,cy:FLAGS:ROADS:SLOT[@x,y]:AT:PASSES[:STATE,MODE[:WATCH]]: see the header. */
    protected void home(String rest) throws Exception {
        objectPass = true;
        String[] parts = rest.split(":");
        String label = "home size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        int height = size[2];
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                println("EMU " + label + " road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
            }
        }
        expectBoatmenWhereSet();
        putWord(STATE + PHASE, 0);
        String[] who = parts[6].split("@");
        long settler = TABLES + 0x40000 + 16L * Integer.parseInt(who[0]);
        int at = Integer.parseInt(parts[7]);
        int passes = Integer.parseInt(parts[8]);
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        byte[] seen = null;
        String nodeSeen = "";
        String rngSeen = "";
        String waitingSeen = "";
        // WATCH: the slot of a second settler whose 16 bytes the lines list (o=) when they changed, as the settler of the
        // slot sets them in a pass.
        long watched = parts.length > 10 ? TABLES + 0x40000 + 16L * Integer.parseInt(parts[10]) : -1;
        byte[] watchedSeen = null;
        int clock = 0;
        for (int pass = 0; pass < passes; pass++) {
            if (pass == at) {
                if (who.length > 1) {
                    String[] xy = who[1].split(",");
                    putInt(settler + 4, ((((long) Integer.parseInt(xy[1])) << bits) + Integer.parseInt(xy[0])) * 4);
                }
                emu.writeMemory(toAddr(settler + 0xa), new byte[] {0x1c});
                if (parts.length > 9) {
                    // STATE,MODE: the state byte and the mode byte (+0xb) the settler takes instead, to reach a branch the
                    // teardown does not (the walk home of a settler that failed to find its storage has mode 1).
                    String[] force = parts[9].split(",");
                    emu.writeMemory(toAddr(settler + 0xa),
                            new byte[] {(byte) Integer.parseInt(force[0]), (byte) Integer.parseInt(force[1])});
                }
            }
            // The setting down: the building at the node is taken down before the pass, as the take-down of a storage on the settler's way.
            for (String takeDown : downSetting.isEmpty() ? new String[0] : downSetting.split(";")) {
                String[] when = takeDown.split("@");
                if (pass == Integer.parseInt(when[0])) {
                    String[] node = when[1].split(",");
                    putInt(REGISTERS, Integer.parseInt(node[0]));
                    putInt(REGISTERS + 4, Integer.parseInt(node[1]));
                    call(0x4617fd);
                }
            }
            switchSetting(pass);
            clock += 8;
            int phase = simulationPass(clock);
            afterPass(pass, clock);
            StringBuilder line = new StringBuilder();
            byte[] now = emu.readMemory(toAddr(settler), 16).clone();
            if (seen == null || !java.util.Arrays.equals(now, seen)) {
                line.append(" s=").append(hex(settler, 16));
                seen = now;
            }
            if (watched >= 0) {
                byte[] otherNow = emu.readMemory(toAddr(watched), 16).clone();
                if (watchedSeen == null || !java.util.Arrays.equals(otherNow, watchedSeen)) {
                    line.append(" o=").append(hex(watched, 16));
                    watchedSeen = otherNow;
                }
            }
            long node = getInt(settler + 4);
            String nodeNow = hex(layerA + layerB + node + 2, 2);
            if (!nodeNow.equals(nodeSeen)) {
                line.append(" n=").append(nodeNow);
                nodeSeen = nodeNow;
            }
            String rngNow = hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + ","
                    + hex4(getWord(STATE + RNG_2));
            if (!rngNow.equals(rngSeen)) {
                line.append(" rng=").append(rngNow);
                rngSeen = rngNow;
            }
            // The storage's list of waiting settlers holds a word for each job at +0x42, the slot of the settler waiting in
            // state 1; the line lists the word of the job of the settler that was sent home.
            int job = (emu.readMemory(toAddr(settler), 1)[0] & 0x7c) >> 2;
            String waitingNow = hex(TABLES + 0x60000 + 0x42 + 2L * job, 2);
            // w<k>= the same word of the storage item in slot k (a storehouse's, from slot 1 on), where the scenario setting stores stands one.
            for (int k = 1; k < getWord(STATE + 0x266); k++) {
                waitingNow += "," + hex(TABLES + 0x60000 + 120L * k + 0x42 + 2L * job, 2);
            }
            if (!waitingNow.equals(waitingSeen)) {
                line.append(" w=").append(waitingNow);
                waitingSeen = waitingNow;
            }
            println("EMU " + label + " pass=" + pass + " phase=" + phase + " clock=" + clock + line);
        }
    }

    /**
     * supply:N:SEED:L:cx,cy:RATE:PASSES[:G,N;G,N...] runs the passes of home with the settler supply (see the header): a castle
     * game whose player block is set up as a free game's start sets it, with the settler rate RATE, and each pass runs
     * Player_MakeSettlers (0x428a75) after the object pass and Player_UpdateSettlerCaps (0x42a3f1) at the last phase.
     */
    protected void supply(String rest) throws Exception {
        objectPass = true;
        String[] parts = rest.split(":");
        supplyRate = Integer.parseInt(parts[4]);
        int passes = Integer.parseInt(parts[5]);
        String label = "supply size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2]
                + " rate=" + supplyRate;
        // HUTS (the part 7, fx,fy,T;...): finished buildings of the type T north-west of the flags fx,fy, as the click h of remove stands them.
        String[] huts = parts.length > 7 && !parts[7].isEmpty() ? parts[7].split(";") : new String[0];
        StringBuilder hutFlags = new StringBuilder();
        for (String hut : huts) {
            hutFlags.append(hutFlags.length() > 0 ? ";" : "").append(hut.split(",")[0]).append(",").append(hut.split(",")[1]);
        }
        int[] size = startWorld(new String[] {parts[0], parts[1], parts[2], parts[3], ""}, label);
        if (size == null) {
            return;
        }
        if (huts.length > 0) {
            emu.writeMemory(toAddr(RECORD), new byte[0x100]);
            putInt(RECORD + 0x82, PLAYERS + 0x1000);
            putInt(REGISTERS + 0x20, RECORD);
            putFlags(hutFlags.toString());
        }
        for (String hut : huts) {
            String[] fields = hut.split(",");
            standHut(label, size[1], size[2], Integer.parseInt(fields[0]), Integer.parseInt(fields[1]), Integer.parseInt(fields[2]));
            if (fields.length > 3) {
                // A fourth field o sets bit 4 of byte 5, Occupied: a military building claims its land only then (docs/rules/territory.md).
                emu.writeMemory(toAddr(lastHut + 5), new byte[] {(byte) (emu.readMemory(toAddr(lastHut + 5), 1)[0] | 0x10)});
            }
        }
        if (parts.length > 6 && !parts[6].isEmpty()) {
            // G,N sets the castle storage's stock word of the good G (+4 + 2 * G of the storage item) to N, as k@G,N of remove.
            for (String good : parts[6].split(";")) {
                String[] gn = good.split(",");
                putWord(TABLES + 0x60000 + 4 + 2L * Integer.parseInt(gn[0]), Integer.parseInt(gn[1]));
            }
        }
        putWord(STATE + PHASE, 0);
        long player = PLAYERS + 0x1000;
        boolean[] used = usedSettlerSlots();
        String state = supplyState(player);
        String knights = state.substring(state.indexOf(',') + 1);
        println("EMU " + label + " pass=start period=" + hex4(getWord(player + 0x122)) + " " + state + " free="
                + hex4(getWord(STATE + 0x48)) + " cap=" + hex4(getWord(STATE + 0x4a)) + "," + hex4(getWord(STATE + 0x58))
                + " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + ","
                + hex4(getWord(STATE + RNG_2)));
        int clock = 0;
        for (int pass = 0; pass < passes; pass++) {
            takeDownSetting(pass);
            clock += 8;
            int phase = simulationPass(clock);
            afterPass(pass, clock);
            StringBuilder line = new StringBuilder();
            boolean[] now = usedSettlerSlots();
            for (int slot = 0; slot < now.length; slot++) {
                if (now[slot] && !used[slot]) {
                    line.append(" s").append(slot).append("=").append(hex(TABLES + 0x40000 + 16L * slot, 16));
                }
            }
            used = now;
            // The countdown moves every pass; a line is written where a settler was made or the knights or the stock changed.
            String stateNow = supplyState(player);
            String knightsNow = stateNow.substring(stateNow.indexOf(',') + 1);
            if (line.length() > 0 || !knightsNow.equals(knights)) {
                knights = knightsNow;
                println("EMU " + label + " pass=" + pass + " phase=" + phase + " clock=" + clock + line + " " + stateNow
                        + " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + ","
                        + hex4(getWord(STATE + RNG_2)));
            }
        }
    }

    /** The setting switch (PASS@X,Y,A;...): presses the storage panel's button A on the storage at the node before the pass PASS. */
    private void switchSetting(int pass) throws Exception {
        switchApplied = true;
        for (String press : switchSetting.isEmpty() ? new String[0] : switchSetting.split(";")) {
            String[] when = press.split("@");
            if (pass == Integer.parseInt(when[0])) {
                String[] args = when[1].split(",");
                long player = PLAYERS + 0x1000;
                putInt(RECORD + 0x82, player);
                putInt(REGISTERS + 0x20, RECORD);
                int x = Integer.parseInt(args[0]);
                int y = Integer.parseInt(args[1]);
                pressSwitch(player, x, y, Integer.parseInt(args[2]));
                println("EMU switch=" + press + switchBytes(x, y));
            }
        }
    }

    /** Byte 1 of the item of the storage whose building stands on the node x,y, and the bytes +0x42 and +0x44 of its flag, in hexadecimal. */
    private String switchBytes(int x, int y) throws Exception {
        long node = getInt(STATE + MAP_BUFFER) + getWord(STATE + 0x36) + (((long) y << getWord(STATE + 0x30)) + x) * 4;
        long item = getInt(TABLES + 0x20000 + 0x12L * getWord(node) + 0xe);
        long flag = TABLES + (long) ITEM_SIZE * getWord(item + 2);
        return " item1=" + Integer.toHexString(emu.readMemory(toAddr(item + 1), 1)[0] & 0xff)
                + " f42=" + Integer.toHexString(emu.readMemory(toAddr(flag + 0x42), 1)[0] & 0xff)
                + " f44=" + Integer.toHexString(emu.readMemory(toAddr(flag + 0x44), 1)[0] & 0xff);
    }

    /**
     * Runs the storage panel's button (195 to 200, the entries of the table at 0x44668c that reach 0x447956, 0x4479a3, 0x447a35,
     * 0x447ac7, 0x447b14, and 0x447ba6: accept goods, refuse goods, empty goods out, accept settlers, refuse settlers, empty
     * settlers out) on the storage whose building stands on the node x,y, with the view's second pointer button held (bit 3 of the
     * view's byte 1) for the buttons that test it (docs/rules/storehouse.md, "The switches"). Returns the sound the click asked for.
     */
    private int pressSwitch(long player, int x, int y, int button) throws Exception {
        long[] entries = {0x447956L, 0x4479a3L, 0x447a35L, 0x447ac7L, 0x447b14L, 0x447ba6L};
        putWord(player + 0xfc, x);
        putWord(player + 0xfe, y);
        int held = button == 196 || button == 197 || button == 199 || button == 200 ? 8 : 0;
        emu.writeMemory(toAddr(RECORD + 1), new byte[] {(byte) held});
        return runClick(entries[button - 195]);
    }

    /** The setting down (PASS@X,Y;...): takes the building at the node down with Building_Remove (0x4617fd) before the pass PASS. */
    private void takeDownSetting(int pass) throws Exception {
        for (String takeDown : downSetting.isEmpty() ? new String[0] : downSetting.split(";")) {
            String[] when = takeDown.split("@");
            if (pass == Integer.parseInt(when[0])) {
                String[] node = when[1].split(",");
                putInt(REGISTERS, Integer.parseInt(node[0]));
                putInt(REGISTERS + 4, Integer.parseInt(node[1]));
                call(0x4617fd);
            }
        }
    }

    /** The settler rate of a supply game (byte 3 of player 0's start parameters). */
    private int supplyRate;

    /** Whether the passes run the settler supply: Player_MakeSettlers after the object pass, Player_UpdateSettlerCaps at phase 32. */
    protected boolean settlerSupply;

    /**
     * Sets up the settler supply before the castle's placement, as a free game's start leaves it: the start parameters of player
     * 0 (Game_SetStartParams, 0x468717: byte 0 12, byte 1 the start stock level, byte 2 40, byte 3 the rate), the numbers
     * Map_SetGeometry (0x42195c) derives from the map's size for one player (the free count +0x48, the share +0x4a, the floor
     * +0x58), and the player block as 0x42055e writes it: byte 2
     * bit 6 (in the game), the knights owed and the knight try at 0, the last clock at 0, the knight step 20000, the knight
     * accumulator 0x8000, the period (60 - rate) * 50, and the countdown at one period. Byte 3 bit 2 (the cap allows settlers)
     * is set as Castle_CreateSettlers sets it.
     */
    private void startSettlerSupply(long player, int level) throws Exception {
        emu.writeMemory(toAddr(STATE + 0x1d6), new byte[] {0x0c, (byte) level, 0x28, (byte) supplyRate});
        int all = (getWord(STATE + WIDTH) >> 5) * (getWord(STATE + HEIGHT) >> 5) * 500;
        putWord(STATE + 0x48, all);
        putWord(STATE + 0x58, all >> 3);
        putWord(STATE + 0x4a, all - (all >> 3));
        byte[] bytes = emu.readMemory(toAddr(player + 2), 2);
        emu.writeMemory(toAddr(player + 2), new byte[] {(byte) (bytes[0] | 0x40), (byte) (bytes[1] | 4)});
        int period = (60 - supplyRate) * 50;
        putWord(player + 0x10c, 0);
        putWord(player + 0x10e, 0);
        putWord(player + 0x11e, 0);
        putWord(player + 0x120, period);
        putWord(player + 0x122, period);
        putWord(player + 0x124, 20000);
        putWord(player + 0x126, 0x8000);
    }

    /** The slots of the settler table in use, from its bitmap (+0xac, bit 7 of a byte for the first of its eight slots). */
    private boolean[] usedSettlerSlots() throws Exception {
        int count = getWord(STATE + 0x25c);
        byte[] bits = emu.readMemory(toAddr(TABLES + 0x50000), (count + 7) / 8);
        boolean[] used = new boolean[count];
        for (int slot = 0; slot < count; slot++) {
            used[slot] = ((bits[slot >> 3] >> (7 - (slot & 7))) & 1) != 0;
        }
        return used;
    }

    /** The countdown, the knight accumulator, the knights owed, and the castle storage's stock of goods 25 and 26. */
    private String supplyState(long player) throws Exception {
        return "timer=" + hex4(getWord(player + 0x120)) + "," + hex4(getWord(player + 0x126)) + ","
                + hex4(getWord(player + 0x10c)) + " goods=" + getWord(TABLES + 0x60000 + 0x36) + ","
                + getWord(TABLES + 0x60000 + 0x38) + storesState();
    }

    /**
     * With the scenario setting stores, the words of each item of the storage table: " st=SLOT:SWORDS,SHIELDS,JOBLESS/..." (the words +0x36, +0x38,
     * and +0x40 of each item in use below the table's count +0x266). Nothing without the setting, so the lines of a game with the castle alone stay.
     */
    private String storesState() throws Exception {
        if (storesSetting.isEmpty()) {
            return "";
        }
        StringBuilder out = new StringBuilder(" st=");
        long bitmap = getInt(STATE + 0xf4);
        int count = getWord(STATE + 0x266);
        boolean first = true;
        for (int slot = 0; slot < count; slot++) {
            if ((emu.readMemory(toAddr(bitmap + slot / 8), 1)[0] >> (7 - slot % 8) & 1) == 0) {
                continue;
            }
            long item = TABLES + 0x60000 + 0x78L * slot;
            out.append(first ? "" : "/").append(slot).append(":").append(getWord(item + 0x36)).append(",")
                    .append(getWord(item + 0x38)).append(",").append(getWord(item + 0x40));
            first = false;
        }
        return out.toString();
    }

    /**
     * carrier:N:SEED:L:cx,cy:FLAGS:ROADS:PASSES[:LATEROADS:AT] runs the item tables' passes with the flag slice 0x46414d
     * (see the header) on a game started as road starts it, and lists each pass what changed in the settlers (the first 64
     * slots), the flags (the first 16 slots), and the storage item.
     */
    protected void carrier(String rest) throws Exception {
        objectPass = false;
        String[] parts = rest.split(":");
        String label = "carrier size=" + parts[0] + " seed=" + parts[1] + " castle=" + parts[3] + " level=" + parts[2];
        int[] size = startWorld(parts, label);
        if (size == null) {
            return;
        }
        int width = size[1];
        if (!parts[5].isEmpty()) {
            for (String road : parts[5].split(";")) {
                println("EMU " + label + " road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
            }
        }
        putWord(STATE + PHASE, 0);
        int passes = Integer.parseInt(parts[6]);
        String late = parts.length > 7 ? parts[7] : "";
        int lateAt = parts.length > 8 ? Integer.parseInt(parts[8]) : -1;
        int flagCount = 16;
        byte[] settlers = emu.readMemory(toAddr(TABLES + 0x40000), 16 * 64).clone();
        byte[] flags = emu.readMemory(toAddr(TABLES), ITEM_SIZE * flagCount).clone();
        byte[] storage = emu.readMemory(toAddr(TABLES + 0x60000), 120).clone();
        StringBuilder start = new StringBuilder();
        for (int f = 0; f < flagCount; f++) {
            if (getWord(TABLES + (long) ITEM_SIZE * f + 0) != 0 || getWord(TABLES + (long) ITEM_SIZE * f + 2) != 0) {
                start.append(" f").append(f).append("=").append(hex(TABLES + (long) ITEM_SIZE * f, ITEM_SIZE));
            }
        }
        println("EMU " + label + " pass=start" + start + " st=" + hex(TABLES + 0x60000, 120));
        String markSeen = "";
        int clock = 0;
        for (int pass = 0; pass < passes; pass++) {
            if (pass == lateAt && !late.isEmpty()) {
                for (String road : late.split(";")) {
                    println("EMU " + label + " late-road=" + road + (silentRoad(width, road) ? " BUILT" : " REFUSED"));
                }
            }
            clock += 8;
            int phase = simulationPass(clock);
            afterPass(pass, clock);
            StringBuilder line = new StringBuilder();
            byte[] now = emu.readMemory(toAddr(TABLES + 0x40000), 16 * 64);
            for (int s = 0; s < 64; s++) {
                if (!java.util.Arrays.equals(java.util.Arrays.copyOfRange(now, 16 * s, 16 * s + 16),
                        java.util.Arrays.copyOfRange(settlers, 16 * s, 16 * s + 16))) {
                    line.append(" s").append(s).append("=").append(hex(TABLES + 0x40000 + 16L * s, 16));
                }
            }
            settlers = now.clone();
            byte[] fnow = emu.readMemory(toAddr(TABLES), ITEM_SIZE * flagCount);
            for (int f = 0; f < flagCount; f++) {
                if (!java.util.Arrays.equals(java.util.Arrays.copyOfRange(fnow, ITEM_SIZE * f, ITEM_SIZE * f + ITEM_SIZE),
                        java.util.Arrays.copyOfRange(flags, ITEM_SIZE * f, ITEM_SIZE * f + ITEM_SIZE))) {
                    line.append(" f").append(f).append("=").append(hex(TABLES + (long) ITEM_SIZE * f, ITEM_SIZE));
                }
            }
            flags = fnow.clone();
            byte[] snow = emu.readMemory(toAddr(TABLES + 0x60000), 120);
            if (!java.util.Arrays.equals(snow, storage)) {
                line.append(" st=").append(hex(TABLES + 0x60000, 120));
                storage = snow.clone();
            }
            markSeen = appendMarks(line, markSeen);
            println("EMU " + label + " pass=" + pass + " phase=" + phase + " clock=" + clock + line);
        }
    }

    /**
     * One pass of the main loop for the item tables as 0x425a10 runs them, without the parts the walk does not
     * touch: the scan that clears the retry bits (0x428728), the phase step (0x4291c2: one more, wrapped at the phase
     * count), then the flag slice (0x46414d), the building slice (0x42cb2d), and the settler slice (0x42f3d9). The
     * clock (+0x206) is the 16-bit whole clock units after this pass. Returns the phase the slices ran with.
     */
    private boolean objectPass;

    /**
     * Appends m= to a pass line when the set of nodes whose byte 1 of record B is not 0 changed, and returns the set.
     * Each node is x,y:BB,FF with that byte and byte 0 of record A. The tile pass (0x44d5b4) draws a figure on a node
     * where bit 7 of that byte is set (0x44d77e).
     */
    protected String appendMarks(StringBuilder line, String seen) throws Exception {
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        int width = getWord(STATE + 0x32) + 1;
        int height = getWord(STATE + 0x34) + 1;
        StringBuilder marks = new StringBuilder();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                long node = (((long) y << bits) + x) * 4;
                int mark = emu.readMemory(toAddr(layerA + layerB + node + 1), 1)[0] & 0xff;
                if (mark != 0) {
                    int flagsByte = emu.readMemory(toAddr(layerA + node), 1)[0] & 0xff;
                    marks.append(marks.length() == 0 ? "" : ";").append(x).append(',').append(y).append(':')
                            .append(String.format("%02X,%02X", mark, flagsByte));
                }
            }
        }
        if (!marks.toString().equals(seen)) {
            line.append(" m=").append(marks);
        }
        return marks.toString();
    }

    /** Runs after each pass of worker, carrier, remove, home, and fight, with the pass number and the clock; EmulateDraw overrides it. */
    protected void afterPass(int pass, int clock) throws Exception {
    }

    /** The draw verb of EmulateDraw.java; emulate.py runs that script for it, so this script refuses it. */
    protected void draw(String rest) throws Exception {
        throw new IllegalArgumentException("draw: runs through EmulateDraw.java (emulate.py)");
    }

    /**
     * Whether startWorld takes flag slot 0 for the dummy the original's game start takes (the allocator 0x45d7ad that
     * ends MapGen_InitParams, 0x421530), so the first flag is slot 1 as in a real game.
     */
    protected boolean reserveFlagZero;

    /**
     * Whether startWorld runs the default transport priority routine 0x445570 on the player block, as the player setup of a new
     * game (0x42055e) does: it writes the rank of each good 1 to 26 at the player's block -0x55 + good. It then runs 0x445643, which writes the evacuation order of the goods at +0x60, and 0x445716, 0x445752,
     * and 0x44579c, the next default routines of that setup (the mines' food words at +0x140 to +0x146, the words at +0x148 to +0x150, and
     * the words at +0x152 to +0x15a).
     */
    protected boolean defaultPriorities;

    /**
     * Whether a pass at the last phase (32) runs the phase routine 0x42965c as Sim_StepPhase (0x4291c2) does while the clock
     * runs: it draws from the generator, then each storage hands a good to the flag whose request ranks highest
     * (docs/rules/construction-materials.md). The clock step it tests (+0x1fe) is set at the start.
     */
    protected boolean phaseRoutine;

    /**
     * Whether the removal lines of remove and construct list the player's messages (the 64 message slots at +0x1df4 of the player block, which
     * Msg_Post 0x431c31 fills) and the player's flag bytes (+0x2 and +0x163) where they changed, as msg= and pl=: the verb mine.
     */
    protected boolean reportMessages;

    /**
     * Whether the removal lines of remove and construct list the gold and morale words of players 0 and 1 where they changed, as gm=: the verb
     * gold. Each player is p:a,b,c,m,s,t,w,k0,k1,k2,k3,k4 in hexadecimal, a, b, and c the accumulators +0x17c (the gold the military buildings
     * hold), +0x178 (their room for it), and +0x180 (the castle's stock of gold), m, s, and t the results of 0x42b1ce (+0x184 the morale,
     * +0x186 the strength ratio, +0x188 the gold total), w the knight strength +0x11a, and k0 to k4 the words -0xe, -0xc, -0xa, -8, and -6
     * (the knights of the levels 0 to 4).
     */
    protected boolean reportGold;

    /**
     * Whether startWorld takes building slot 0 for the dummy the original's game start takes (the allocator 0x45da8f at the
     * end of MapGen_InitParams), so the castle is building slot 1 as in a real game: a settler that enters a building whose
     * link is 0 takes state 0x19 (0x43c9cf), so a castle in slot 0 never takes a settler home.
     */
    protected boolean reserveBuildingZero;

    // The castle's handler (building type 0x18, 0x42e7e0) sets the scratch word [EDI+0x30] to a map-table address on every
    // turn, and the pig farm's handler (0x42e0fa, which has no preamble of its own) reads its rank through that word as the handlers
    // before it left it. In the original a pig farm whose handler runs after the castle's, with no handler between them that loads
    // the player block, therefore reads its rank from unrelated memory (docs/rules/pig-farming.md). The engine does not model that
    // value: it always reads the player word (a stand-in). The part "castle-off@PASS" of a goods or remove command makes the
    // emulator take the player word, so the rest of the rule can be compared: it sets the castle's building type to 0, whose handler
    // returns at once, for the building slice of each pass from that pass on (counted from the first pass the command runs); the
    // type is back for the settler slice, which reads the door speed of the type.
    private int castleOffAt = -1;
    private int passesRun;

    private String[] withoutCastleOff(String[] parts) {
        java.util.List<String> kept = new java.util.ArrayList<>();
        for (String part : parts) {
            if (part.startsWith("castle-off@")) {
                castleOffAt = Integer.parseInt(part.substring("castle-off@".length()));
            } else {
                kept.add(part);
            }
        }
        return kept.toArray(new String[0]);
    }

    private int simulationPass(int clock) throws Exception {
        boolean castleOff = castleOffAt >= 0 && passesRun++ >= castleOffAt;
        long castleType = getInt(STATE + 0x9c) + (reserveBuildingZero ? 0x12 : 0) + 4;
        putWord(STATE + CLOCK, clock);
        putInt(STATE + ELAPSED, 8);
        call(0x428728);
        if (objectPass) {
            call(0x428d10);
        }
        if (settlerSupply) {
            // The end of 0x4286d8: Player_MakeSettlers (0x428a75) for each of the four player blocks.
            for (int offset : new int[] {0x64, 0x68, 0x6c, 0x70}) {
                putInt(REGISTERS + 0x30, getInt(STATE + offset));
                call(0x428a75);
            }
        }
        int phase = (getWord(STATE + PHASE) + 1) % PHASE_COUNT;
        putWord(STATE + PHASE, phase);
        if (phaseRoutine && phase == PHASE_COUNT - 1) {
            // The hand-out's direct path (0x42a250) reads the state of the settler the served building names as its worker, which is slot 0 for a
            // building with no worker: the dummy of a real game (0x421530), whose state is 0, and the castle's own settler here
            // without the setting dummy=settler. So the state byte of slot 0 reads 0 for the call, and the path stays as a real game's.
            long first = getInt(STATE + 0xa0) + 0xa;
            byte[] state = emu.readMemory(toAddr(first), 1);
            emu.writeMemory(toAddr(first), new byte[] {0});
            call(0x42965c);
            emu.writeMemory(toAddr(first), state);
        } else if (settlerSupply && phase == PHASE_COUNT - 1) {
            // Player_UpdateSettlerCaps, the first routine 0x42965c runs while the clock runs, without the goods hand-out after it.
            call(0x42a3f1);
        }
        call(0x46414d);
        byte[] kept = emu.readMemory(toAddr(castleType), 1);
        if (castleOff) {
            emu.writeMemory(toAddr(castleType), new byte[] {0});
        }
        call(0x42cb2d);
        if (castleOff) {
            emu.writeMemory(toAddr(castleType), kept);
        }
        call(0x42f3d9);
        if (statistics) {
            recordStatistics(clock / 8);
            statisticsApplied = true;
        }
        return phase;
    }

    protected long getInt(long address) throws Exception {
        byte[] bytes = emu.readMemory(toAddr(address), 4);
        return (bytes[0] & 0xffL) | ((bytes[1] & 0xffL) << 8) | ((bytes[2] & 0xffL) << 16) | ((bytes[3] & 0xffL) << 24);
    }

    private static final long[] ROAD_DRAW_ROUTINES = {0x428008L, 0x428105L, 0x4281ccL};
    private static final long ROAD_LIST = 0x25000000L;
    private static final long ROAD_NODES = 0x25100000L;

    /**
     * roaddraw:SEED:COUNT runs the road strip routines on random cases (see the header). The routines read their node
     * and its neighbours through a list of node pointers at +0x28 of the register block: the node at the list
     * pointer, its east neighbour at +4, its south neighbour at +0x52, its south-east neighbour at +0x56, its north
     * neighbour at -0x52, its west neighbour at -4 (the list of the row pass 0x427c09). The pass routines
     * (0x427d3e, 0x427e3a, 0x427f1f) load the height words of the node and of the neighbour the road leads to into
     * +0x18 and +0x1c of the register block before the call; this does the same.
     */
    private void roaddraw(String rest) throws Exception {
        String[] parts = rest.split(":");
        java.util.Random random = new java.util.Random(Long.parseLong(parts[0]));
        int count = Integer.parseInt(parts[1]);
        String[] names = {"a", "n", "e", "s", "se", "w"};
        // The list entry offsets of the node and its north, east, south, south-east, and west neighbours.
        int[] offsets = {0, -0x52, 4, 0x52, 0x56, -4};
        long list = ROAD_LIST + 0x200;
        for (int i = 0; i < count; i++) {
            prepare();
            int direction = random.nextInt(3);
            int row = 100 + random.nextInt(300);
            int column = random.nextInt(600);
            int[] height = new int[6];
            int[] terrain = new int[6];
            int base = 6 + random.nextInt(14);
            for (int k = 0; k < 6; k++) {
                height[k] = Math.max(0, Math.min(31, base + random.nextInt(11) - 5));
                terrain[k] = random.nextInt(256);
                long node = ROAD_NODES + 16L * k;
                emu.writeMemory(toAddr(node), new byte[] {0, (byte) height[k], (byte) terrain[k], 0});
                putInt(list + offsets[k], node);
            }
            putInt(REGISTERS + 0x28, list);
            // The word of the node and of the neighbour the road leads to: the flag byte high, the height byte low.
            int target = direction == 0 ? 2 : direction == 1 ? 4 : 3;
            putWord(REGISTERS + 0x18, height[0]);
            putWord(REGISTERS + 0x1c, height[target]);
            putWord(REGISTERS, row);
            putWord(REGISTERS + 4, column);
            runTo(ROAD_DRAW_ROUTINES[direction], 0x406120);
            StringBuilder line = new StringBuilder("EMU roaddraw dir=" + direction + " row=" + row + " column=" + column);
            for (int k = 0; k < 6; k++) {
                line.append(" ").append(names[k]).append("=").append(height[k]).append(",").append(terrain[k]);
            }
            line.append(" x=").append((short) getWord(REGISTERS)).append(" y=").append((short) getWord(REGISTERS + 4))
                    .append(" mask=").append(getWord(REGISTERS + 8)).append(" texture=").append(getWord(REGISTERS + 0xc));
            println(line.toString());
        }
    }

    /** The bytes that differ between two copies of the map: "x,y:index=old>new/..." for each tile, as flagput prints. */
    private static String changes(byte[] before, byte[] after, int width, int height) {
        StringBuilder changed = new StringBuilder();
        for (int ty = 0; ty < height; ty++) {
            for (int tx = 0; tx < width; tx++) {
                int a = ty * 8 * width + tx * 4;
                int b = a + 4 * width;
                StringBuilder diff = new StringBuilder();
                for (int i = 0; i < 8; i++) {
                    int at = (i < 4 ? a : b) + (i & 3);
                    if (after[at] != before[at]) {
                        diff.append("/").append(i).append("=").append(String.format("%02X>%02X", before[at] & 0xff,
                                after[at] & 0xff));
                    }
                }
                if (diff.length() > 0) {
                    changed.append(" ").append(tx).append(",").append(ty).append(":").append(diff.substring(1));
                }
            }
        }
        return changed.toString().trim();
    }

    /** peek:ADDRESS:COUNT prints COUNT bytes of the program at the address, for an investigation at the console. */
    private void peek(String rest) throws Exception {
        String[] parts = rest.split(":");
        long address = Long.parseLong(parts[0], 16);
        StringBuilder values = new StringBuilder();
        for (byte v : emu.readMemory(toAddr(address), Integer.parseInt(parts[1]))) {
            values.append(String.format("%02X", v & 0xff));
        }
        println("EMU peek " + parts[0] + " " + values);
    }

    /** The five rows of 26 start stock values that the castle placement interpolates between (0x442e8a). */
    private void stockrows() throws Exception {
        for (int row = 0; row < 5; row++) {
            StringBuilder values = new StringBuilder();
            for (byte v : emu.readMemory(toAddr(0x442e8aL + 26 * row), 26)) {
                values.append(values.length() == 0 ? "" : ",").append(v & 0xff);
            }
            println("EMU stockrows row=" + row + " values=" + values);
        }
    }

    /**
     * FreeGame_RandomizeOpponents (0x4692d4) for a free-game seed (the three words at +0x364): prints the 20
     * setting bytes it writes at +0x36a to +0x37d. The human player's start stock level is the byte at +0x37a.
     */
    private void opponents(String rest) throws Exception {
        int[] seed = words(rest);
        putSeed(seed);
        call(0x4692d4);
        StringBuilder values = new StringBuilder();
        for (byte v : emu.readMemory(toAddr(STATE + 0x36a), 20)) {
            values.append(values.length() == 0 ? "" : ",").append(v & 0xff);
        }
        println("EMU opponents seed=" + rest.toUpperCase() + " settings=" + values);
    }

    protected static final long PLAYERS = 0x22000000L;
    protected static final long TABLES = 0x23000000L;
    private static final int LEVEL = 0x162;

    protected void zero(long address, int length) throws Exception {
        emu.writeMemory(toAddr(address), new byte[length]);
    }

    /**
     * The castle placement (0x442704, the routine of the mission start that the click handler 0x442630 repeats
     * after its check) for a player without a castle. The command is castle:N:S0,S1,S2:L:x,y;x,y;... with the
     * arguments of gen, the start stock level L (player byte +0x162, decimal) and the tiles to try, each from
     * the generated map alone. Per tile it runs the evaluator (0x44b6e6); a tile it does not give the pair
     * (7, 5) is REFUSED and nothing else runs. Otherwise it runs the placement and prints the 26 stock words of
     * the storage item, and the FNV-1a digests of the map bytes by position in the two records of a tile, and the
     * tiles whose bytes changed with their old and new values.
     */
    private void castle(String rest) throws Exception {
        String[] parts = rest.split(":");
        int[] size = generate(parts[0] + ":" + parts[1], false);
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        byte[] before = emu.readMemory(toAddr(MAP), bytes).clone();
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putInt(STATE + 0x352, 2);
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        putInt(STATE + 0x78, PLAYERS + 0x9000);
        putInt(STATE + 0x7c, PLAYERS + 0x9400);
        putInt(STATE + 0x98, TABLES);
        putInt(STATE + 0xa4, TABLES + 0x10000);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        putInt(STATE + 0xa8, TABLES + 0x30000);
        putInt(STATE + 0xa0, TABLES + 0x40000);
        putInt(STATE + 0xac, TABLES + 0x50000);
        putInt(STATE + 0xf0, TABLES + 0x60000);
        putInt(STATE + 0xf4, TABLES + 0x70000);
        putInt(REGISTERS + 0x30, PLAYERS + 0x1000);
        byte[] stateBefore = emu.readMemory(toAddr(STATE), 0x1000).clone();
        for (String levelText : parts[2].split(",")) {
        int level = Integer.parseInt(levelText);
        for (String tile : parts[3].split(";")) {
            String[] xy = tile.split(",");
            int x = Integer.parseInt(xy[0]);
            int y = Integer.parseInt(xy[1]);
            emu.writeMemory(toAddr(STATE), stateBefore.clone());
            emu.writeMemory(toAddr(MAP), before.clone());
            zero(PLAYERS, 0xa000);
            zero(TABLES, 0x80000);
            for (int i = 0; i < 4; i++) {
                putWord(PLAYERS + 0x1000 + 0x2000 * i, i);
            }
            putWord(STATE + 0x258, 100);
            putWord(STATE + 0x25a, 100);
            putWord(STATE + 0x25c, 100);
            putWord(STATE + 0x264, 100);
            for (int offset : new int[] {0x25e, 0x260, 0x262, 0x266}) {
                putWord(STATE + offset, 0);
            }
            long player = PLAYERS + 0x1000;
            putWord(player + 0xfc, x);
            putWord(player + 0xfe, y);
            emu.writeMemory(toAddr(player + LEVEL), new byte[] {(byte) level});
            call(0x44b6e6);
            byte[] result = emu.readMemory(toAddr(player + 0x100), 4);
            int kind = result[0] & 0xff;
            int site = result[1] & 0xff;
            int found = (result[2] & 0xff) | ((result[3] & 0xff) << 8);
            if (kind != 7 || site != 5) {
                println("EMU castle size=" + size[0] + " tile=" + x + "," + y + " level=" + level + " evaluator="
                        + kind + "." + site + "." + found + " REFUSED");
                continue;
            }
            call(0x442704);
            StringBuilder stock = new StringBuilder();
            long item120 = TABLES + 0x60000;
            for (int i = 0; i < 26; i++) {
                stock.append(i == 0 ? "" : ",").append(getWord(item120 + 6 + 2 * i));
            }
            byte[] after = emu.readMemory(toAddr(MAP), bytes).clone();
            long[] hash = new long[8];
            java.util.Arrays.fill(hash, 0xcbf29ce484222325L);
            StringBuilder changed = new StringBuilder();
            int changes = 0;
            for (int ty = 0; ty < height; ty++) {
                for (int tx = 0; tx < width; tx++) {
                    int a = ty * 8 * width + tx * 4;
                    int b = a + 4 * width;
                    StringBuilder diff = new StringBuilder();
                    for (int i = 0; i < 8; i++) {
                        int at = (i < 4 ? a : b) + (i & 3);
                        hash[i] = (hash[i] ^ (after[at] & 0xff)) * 0x100000001b3L;
                        if (after[at] != before[at]) {
                            diff.append(" ").append(i).append("=").append(String.format("%02X>%02X",
                                    before[at] & 0xff, after[at] & 0xff));
                        }
                    }
                    if (diff.length() > 0) {
                        changes++;
                        changed.append(" ").append(tx).append(",").append(ty).append(":").append(diff.toString()
                                .trim().replace(" ", "/"));
                    }
                }
            }
            StringBuilder digests = new StringBuilder();
            for (int i = 0; i < 8; i++) {
                digests.append(String.format(" %016X", hash[i]));
            }
            println("EMU castle size=" + size[0] + " tile=" + x + "," + y + " level=" + level + " evaluator="
                    + kind + "." + site + "." + found + " stock=" + stock + " layers=" + digests.toString().trim()
                    + " changes=" + changes);
            println("EMU castle-changes tile=" + x + "," + y + changed);
            if (parts.length > 4) {
                // The evaluator for the player now that the castle stands, on every tile (site 4 is a large building).
                println("EMU castle-sites tile=" + x + "," + y + " level=" + level + sweep(width, height, player, false, 4));
                println("EMU castle-flags tile=" + x + "," + y + " level=" + level + flagSweep(width, height, player, false));
            }
            StringBuilder settlers = new StringBuilder();
            int created = getWord(STATE + 0x262);
            for (int i = 0; i < created; i++) {
                settlers.append(" ").append(String.format("%02X", emu.readMemory(toAddr(TABLES + 0x40000 + 16L * i), 1)[0] & 0xff));
            }
            println("EMU castle-settlers tile=" + x + "," + y + " level=" + level + " count=" + created
                    + " first-bytes=" + settlers.toString().trim() + " player=" + String.format("b2=%02X b3=%02X p108=%d p116=%d",
                    emu.readMemory(toAddr(player + 2), 1)[0] & 0xff, emu.readMemory(toAddr(player + 3), 1)[0] & 0xff,
                    getWord(player + 0x108), getWord(player + 0x116)));
            }
        }
    }


    /** The owner bits (top three bits of the height byte) of every node, from the layer of heights. */
    private byte[] ownersOf(int width, int height) throws Exception {
        long layer = getInt(STATE + MAP_BUFFER);
        int bits = getWord(STATE + 0x30);
        byte[] owners = new byte[width * height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                owners[y * width + x] = (byte) (emu.readMemory(toAddr(layer + (((long) y << bits) + x) * 4 + 1), 1)[0] & 0xe0);
            }
        }
        return owners;
    }

    /** mission:N:S0,S1,S2:L:cx,cy:BUILDINGS; see the header. */
    protected void mission(String rest) throws Exception {
        String[] parts = rest.split(":");
        String label = "mission size=" + parts[0] + " level=" + parts[2] + " castle=" + parts[3];
        boolean enemyFirst = parts.length > 5 && parts[5].equals("distfirst");
        if (enemyFirst) {
            // The sixth part "distfirst": the second party's buildings stand before the castle is placed, so the scan 0x442704 runs
            // at the castle's placement with the other party's land near. The line "castle-placed" gives the distances after it.
            beforeCastle = () -> secondParty(label, parts);
        }
        int[] size = startWorld(new String[] {parts[0], parts[1], parts[2], parts[3], ""}, label);
        if (size == null) {
            return;
        }
        if (enemyFirst) {
            println("EMU " + label + " castle-placed dist=" + distances());
            return;
        }
        secondParty(label, parts);
        secondPartyPasses(label, parts);
    }

    /** The code a verb runs in startWorld just before the castle's placement 0x442704, or null. */
    private interface Step {
        void run() throws Exception;
    }

    private Step beforeCastle;

    /** The setup of the mission 6 branch of 0x41eeeb for player 1 and the placement of its buildings; see the header. */
    private void secondParty(String label, String[] parts) throws Exception {
        boolean dist = parts.length > 5 && parts[5].startsWith("dist");
        boolean enemyFirst = parts.length > 5 && parts[5].equals("distfirst");
        int width = getWord(STATE + 0x32) + 1;
        int height = getWord(STATE + 0x34) + 1;
        long layer = getInt(STATE + MAP_BUFFER);
        int bits = getWord(STATE + 0x30);
        long player0 = PLAYERS + 0x1000;
        long player1 = PLAYERS + 0x3000;
        putInt(REGISTERS + 0x30, player1);
        String[] buildings = parts[4].split(";");
        byte[] seen = ownersOf(width, height);
        // 0x41eeeb: the nodes round the first building take the owner bits of player 1 before the building is placed, the player
        // block is marked in the game and the counts start as the mission leaves them.
        String[] first = buildings[0].split(",");
        int fx = Integer.parseInt(first[0]);
        int fy = Integer.parseInt(first[1]);
        int[][] around = {{0, 0}, {1, 0}, {1, 1}, {0, 1}, {-1, 0}, {-1, -1}, {0, -1}};
        for (int[] step : around) {
            int nx = (fx + step[0] + width) % width;
            int ny = (fy + step[1] + height) % height;
            long at = layer + (((long) ny << bits) + nx) * 4 + 1;
            int old = emu.readMemory(toAddr(at), 1)[0] & 0xff;
            emu.writeMemory(toAddr(at), new byte[] {(byte) ((old & 0x1f) | 0xa0)});
        }
        emu.writeMemory(toAddr(player1 + 2), new byte[] {(byte) (emu.readMemory(toAddr(player1 + 2), 1)[0] | 1)});
        putWord(player1, 1);
        putInt(player1 + 0x112, 7);
        putInt(player1 + 0x116, 0x1d);
        putInt(player1 + 0x11a, 0);
        // 0x41eeeb writes the occupation bytes of both parties in the mission 6 branch: 0x40404040 for player 0 (occupation 4, kept
        // minimum 0 on every line, before the second party is set up) and 0x44444444 for player 1.
        putInt(player0 - 4, 0x40404040L);
        putInt(player1 - 4, 0x44444444L);
        if (dist && !enemyFirst) {
            // The castle after its placement (0x442704 runs the scan), before the second party's land exists.
            println("EMU " + label + " start dist=" + distances());
        }
        for (String text : buildings) {
            String[] fields = text.split(",");
            int x = Integer.parseInt(fields[0]);
            int y = Integer.parseInt(fields[1]);
            int type = Integer.parseInt(fields[2]);
            putWord(player1 + 0xfc, x);
            putWord(player1 + 0xfe, y);
            putWord(STATE + 0x27a, type);
            call(0x44b6e6);
            byte[] verdict = emu.readMemory(toAddr(player1 + 0x100), 2);
            String eval = (verdict[0] & 0xff) + "." + (verdict[1] & 0xff);
            call(0x41f2d2);
            long item = getInt(REGISTERS + 0x20);
            int count = (emu.readMemory(toAddr(item + 8), 1)[0] & 0xff) >> 4;
            StringBuilder knights = new StringBuilder();
            int slot = getWord(item + 10);
            for (int i = 0; i < count; i++) {
                long settler = TABLES + 0x40000 + 16L * slot;
                knights.append(i == 0 ? "" : ",").append(hex(settler, 16));
                slot = getWord(settler + 0xe);
            }
            byte[] now = ownersOf(width, height);
            StringBuilder changed = new StringBuilder();
            for (int i = 0; i < now.length; i++) {
                if (now[i] != seen[i]) {
                    int owner = (now[i] & 0xff) >> 5;
                    changed.append(changed.length() == 0 ? "" : ";").append(i % width).append(",").append(i / width)
                            .append(":").append(owner);
                }
            }
            seen = now;
            StringBuilder counts = new StringBuilder();
            for (int i = 0; i < 4; i++) {
                counts.append(i == 0 ? "" : ",").append(getInt(PLAYERS + 0x1000 + 0x2000L * i + 0x112));
            }
            if (!quietPlacement) {
                println("EMU " + label + " building=" + x + "," + y + "," + type + " eval=" + eval + " item=" + hex(item, 14)
                        + " knights=" + knights + " counts=" + counts + " made=" + getInt(player1 + 0x11a) + " held="
                        + getWord(player1 - 0xe) + " changed=" + changed
                        + (dist ? " dist=" + distances() : ""));
            }
        }
    }

    /** The attack verb; see the header. */
    protected void attack(String rest) throws Exception {
        String[] parts = rest.split(":");
        String label = "attack size=" + parts[0] + " level=" + parts[2] + " castle=" + parts[3];
        int[] size = startWorld(new String[] {parts[0], parts[1], parts[2], parts[3], ""}, label);
        if (size == null) {
            return;
        }
        long player0 = PLAYERS + 0x1000;
        secondParty(label, new String[] {parts[0], parts[1], parts[2], parts[3], parts[4], "dist"});
        int width = getWord(STATE + 0x32) + 1;
        int bits = getWord(STATE + 0x30);
        java.util.List<Long> ownItems = new java.util.ArrayList<>();
        for (String text : parts[5].isEmpty() ? new String[0] : parts[5].split(";")) {
            String[] fields = text.split(",");
            int x = Integer.parseInt(fields[0]);
            int y = Integer.parseInt(fields[1]);
            int type = Integer.parseInt(fields[2]);
            String levels = fields.length > 3 ? fields[3] : "";
            putInt(REGISTERS + 0x30, player0);
            putWord(player0 + 0xfc, x);
            putWord(player0 + 0xfe, y);
            putWord(STATE + 0x27a, type);
            call(0x44b6e6);
            byte[] verdict = emu.readMemory(toAddr(player0 + 0x100), 2);
            call(0x41f2d2);
            long item = getInt(REGISTERS + 0x20);
            int count = (emu.readMemory(toAddr(item + 8), 1)[0] & 0xff) >> 4;
            int slot = getWord(item + 10);
            StringBuilder knights = new StringBuilder();
            for (int i = 0; i < count; i++) {
                long settler = TABLES + 0x40000 + 16L * slot;
                if (i < levels.length()) {
                    int level = levels.charAt(i) - '0';
                    emu.writeMemory(toAddr(settler), new byte[] {(byte) (0x58 + 4 * level)});
                }
                knights.append(i == 0 ? "" : ",").append(hex(settler, 1)).append("@").append(slot);
                slot = getWord(settler + 0xe);
            }
            ownItems.add(item);
            println("EMU " + label + " own=" + x + "," + y + "," + type + " eval=" + (verdict[0] & 0xff) + "." + (verdict[1] & 0xff)
                    + " item=" + hex(item, 14) + " knights=" + knights);
        }
        println("EMU " + label + " dist=" + distances());
        for (String text : parts.length > 9 && !parts[9].isEmpty() ? parts[9].split(";") : new String[0]) {
            if (text.indexOf('@') < 0) {
                continue;
            }
            String[] set = text.substring(text.indexOf('@') + 1).split(",");
            if (text.startsWith("bo@")) {
                // bo@INDEX,OFFSET,VALUE: bits or-ed into the byte at +OFFSET of the item of player 0's INDEXth own building (0 first),
                // for example bo@0,5,32 sets bit 5 of its byte 5, the bit that makes the building no source of knights.
                long item = ownItems.get(Integer.parseInt(set[0]));
                long at = item + Integer.parseInt(set[1]);
                emu.writeMemory(toAddr(at), new byte[] {(byte) (emu.readMemory(toAddr(at), 1)[0] | Integer.parseInt(set[2]))});
                continue;
            }
            if (text.startsWith("foe@")) {
                // foe@INDEX: a settler of player 1 (the table's slot 100) stands on the flag, south-east, of player 0's INDEXth own
                // building: the settler's byte 0 names player 1 and the flag node's second word names the settler's slot, as the
                // launch 0x44ad82 reads them.
                long item = ownItems.get(Integer.parseInt(set[0]));
                long flagNode = (getInt(item) + getInt(STATE + 8)) & getInt(STATE);
                long recordB = getInt(STATE + 0x24) + (short) getWord(STATE + 0x36) + flagNode;
                int slot = 100;
                emu.writeMemory(toAddr(getInt(STATE + 0xa0) + 16L * slot), new byte[] {1});
                putWord(recordB + 2, slot);
                continue;
            }
            int offset = Integer.parseInt(set[0]);
            int value = Integer.parseInt(set[1]);
            if (text.startsWith("p0o@")) {
                emu.writeMemory(toAddr(player0 + offset), new byte[] {(byte) (emu.readMemory(toAddr(player0 + offset), 1)[0] | value)});
            } else if (text.startsWith("p0w@")) {
                putWord(player0 + offset, value);
            } else if (text.startsWith("p0b@")) {
                emu.writeMemory(toAddr(player0 + offset), new byte[] {(byte) value});
            }
        }
        String[] click = parts[6].split(",");
        long node = (((long) Integer.parseInt(click[1]) << bits) + Integer.parseInt(click[0])) * 4;
        putInt(REGISTERS + 0x30, player0);
        emu.writeMemory(toAddr(RECORD), new byte[0x100]);
        putInt(RECORD + 0x82, player0);
        putInt(REGISTERS + 0x20, RECORD);
        putInt(REGISTERS + 0x28, MAP);
        putInt(REGISTERS, node);
        int sound = runClick(0x443cf0L);
        println("EMU " + label + " window=" + windowWords(sound, RECORD, player0));
        String count = parts[7];
        long[] quick = {0x44abbaL, 0x44abefL, 0x44ac31L, 0x44ac80L};
        String[] names = {"near", "far", "very", "all"};
        for (int i = 0; i < 4; i++) {
            if (count.equals(names[i])) {
                runClick(quick[i]);
            }
        }
        if (count.matches("\\d+")) {
            int wanted = Integer.parseInt(count);
            for (int guard = 0; guard < 200 && getWord(player0 + 0x136) != wanted; guard++) {
                int before = getWord(player0 + 0x136);
                runClick(before < wanted ? 0x44acdcL : 0x44ab85L);
                if (getWord(player0 + 0x136) == before) {
                    break;
                }
            }
        }
        int launchSound = runClick(0x44ad2bL);
        println("EMU " + label + " launch=" + launchSound + "," + getWord(player0 + 0x136) + " " + attackState(true));
        int passes = Integer.parseInt(parts[8]);
        String seen = null;
        int clock = 0;
        for (int pass = 0; pass < passes; pass++) {
            clock += 8;
            if (parts.length > 9 && parts[9].contains("nodefend")) {
                // The target's byte 12 bit 0, which the launch sets (0x44b27e) and state 0x2c clears with a message (docs/rules/military-fight.md:
                // it sends no defender), is cleared before each pass: the walk and the arrival without that message.
                long targetItem = TABLES + 0x20000 + 0x12L * getWord(player0 + 0x134) + 0xc;
                emu.writeMemory(toAddr(targetItem), new byte[] {(byte) (emu.readMemory(toAddr(targetItem), 1)[0] & 0xfe)});
            }
            simulationPass(clock);
            String now = attackState(false);
            if (!now.equals(seen)) {
                println("EMU " + label + " pass=" + pass + " " + now);
                seen = now;
            }
            afterPass(pass, clock);
        }
    }

    private boolean quietPlacement;

    /** The 16 bytes' fields a fight line lists for a knight: bytes 0 and 1, the state to byte 13, the link word, the node. */
    private String knightToken(long settler) throws Exception {
        return hex(settler, 2) + "." + hex(settler + 10, 4) + "." + hex(settler + 14, 2) + "." + hex(settler + 4, 4);
    }

    /** The strength dword (+0x11a) of a player block and its counts of knights by level (-0xe to -6), as a fight line lists them. */
    private String knightCounts(long player) throws Exception {
        StringBuilder out = new StringBuilder(String.valueOf(getInt(player + 0x11a))).append("/");
        for (int level = 0; level < 5; level++) {
            out.append(level == 0 ? "" : ".").append(getWord(player - 0xe + 2L * level));
        }
        return out.toString();
    }

    /** The node's owner bits (the top three bits of its height byte: 0 nobody, 4 to 7 the players 0 to 3). */
    private int landOf(long node) throws Exception {
        return (emu.readMemory(toAddr(getInt(STATE + MAP_BUFFER) + node + 1), 1)[0] & 0xe0) >> 5;
    }

    /** Takes a slot of the settler table as the placement does (0x45e121) and writes the knight's 16 bytes; returns the slot. */
    private int newKnight(int owner, int level, long node, int dx, int dy, int state) throws Exception {
        putInt(REGISTERS + 0x20, 0);
        call(0x45e121);
        int slot = getWord(REGISTERS + 0x1c);
        long settler = TABLES + 0x40000 + 16L * slot;
        if (getInt(REGISTERS + 0x24) != settler) {
            throw new IllegalStateException("the allocator gave another item than slot " + slot);
        }
        byte[] bytes = new byte[16];
        bytes[0] = (byte) (0x58 + 4 * level + owner);
        bytes[4] = (byte) node;
        bytes[5] = (byte) (node >> 8);
        bytes[6] = (byte) (node >> 16);
        bytes[7] = (byte) (node >> 24);
        bytes[10] = (byte) state;
        bytes[11] = (byte) dx;
        bytes[12] = (byte) dy;
        bytes[15] = (byte) state;
        emu.writeMemory(toAddr(settler), bytes);
        return slot;
    }

    /**
     * fight:NAME:N:S0,S1,S2:L:cx,cy:BX,BY,T:AL,DL,MORALE:PASSES[:MODE]; see the header. Prints the lines of a recording fixture
     * (docs/rules/military-fight.md) instead of "EMU" lines: a "# NAME fight:..." header and the scenario's lines.
     */
    protected void fight(String rest) throws Exception {
        String[] parts = rest.split(":");
        println("# " + parts[0] + " fight:" + rest);
        quietPlacement = true;
        int[] size = startWorld(new String[] {parts[1], parts[2], parts[3], parts[4], ""}, "fight");
        if (size == null) {
            return;
        }
        secondParty("fight", new String[] {parts[1], parts[2], parts[3], parts[4], parts[5]});
        String[] building = parts[5].split(",");
        String[] fighters = parts[6].split(",");
        int attackerLevel = Integer.parseInt(fighters[0]);
        // One digit for each defender, from the head of the building's list (the tail, the oldest knight, comes out first).
        String defenderLevels = fighters[1];
        int morale = Integer.parseInt(fighters[2], 16);
        int passes = Integer.parseInt(parts[7]);
        boolean field = parts.length > 8 && parts[8].equals("field");
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long player0 = PLAYERS + 0x1000;
        long player1 = PLAYERS + 0x3000;
        long hutNode = ((((long) Integer.parseInt(building[1])) << bits) + Integer.parseInt(building[0])) * 4;
        long item = TABLES + 0x20000 + 0x12L * getWord(layerA + layerB + hutNode);
        if ((emu.readMemory(toAddr(item + 4), 1)[0] & 0xfc) != (Integer.parseInt(building[2]) << 2)) {
            throw new IllegalStateException("no building of the type " + building[2] + " at " + parts[5]);
        }
        long flagNode = (getInt(item) + getInt(STATE + 8)) & getInt(STATE);
        // The placement gives the building as many knights as its room. The fight takes the defenders the scenario names from the
        // head of the building's list (none with field), so the other knights go: their records are cleared and the list is cut.
        int head = getWord(item + 10);
        int keep = field ? 0 : defenderLevels.length();
        int[] defenders = new int[field ? 1 : keep];
        int slot = head;
        for (int index = 0; slot != 0; index++) {
            long settler = TABLES + 0x40000 + 16L * slot;
            int next = getWord(settler + 0xe);
            if (index < keep) {
                if (index == keep - 1) {
                    putWord(settler + 0xe, 0);
                }
                defenders[index] = slot;
            } else {
                emu.writeMemory(toAddr(settler), new byte[16]);
            }
            slot = next;
        }
        if (!field && defenders[keep - 1] == 0) {
            throw new IllegalStateException("the building holds fewer than " + keep + " knights");
        }
        if (field) {
            putWord(item + 10, 0);
        }
        emu.writeMemory(toAddr(item + 8), new byte[] {(byte) (keep << 4)});
        int attacker;
        if (field) {
            // Both knights walk in the free walk (state 0x35), side by side, with a vector that leads past each other.
            attacker = newKnight(0, attackerLevel, flagNode, 6, 0, 0x35);
            long eastNode = (flagNode + 4) & getInt(STATE);
            defenders[0] = newKnight(1, defenderLevels.charAt(0) - '0', eastNode, -6, 0, 0x35);
            putWord(layerA + layerB + eastNode + 2, defenders[0]);
        } else {
            for (int index = 0; index < keep; index++) {
                emu.writeMemory(toAddr(TABLES + 0x40000 + 16L * defenders[index]),
                        new byte[] {(byte) (0x59 + 4 * (defenderLevels.charAt(index) - '0'))});
            }
            // The attacker stands on the building's flag in state 0x34, as the walk of the attack leaves it (docs/rules/military-attack.md).
            attacker = newKnight(0, attackerLevel, flagNode, 0, 0, 0x34);
            // The launch sets bit 0 of byte 12 of the target's item (0x44b279).
            emu.writeMemory(toAddr(item + 0xc), new byte[] {(byte) (emu.readMemory(toAddr(item + 0xc), 1)[0] | 1)});
        }
        putWord(layerA + layerB + flagNode + 2, attacker);
        long settlerA = TABLES + 0x40000 + 16L * attacker;
        long[] settlerDs = new long[defenders.length];
        for (int index = 0; index < defenders.length; index++) {
            settlerDs[index] = TABLES + 0x40000 + 16L * defenders[index];
        }
        // The strength and the counts of each player hold exactly the knights of the fight.
        emu.writeMemory(toAddr(player0 - 0xe), new byte[10]);
        emu.writeMemory(toAddr(player1 - 0xe), new byte[10]);
        putInt(player0 + 0x11a, 1L << attackerLevel);
        putWord(player0 - 0xe + 2L * attackerLevel, 1);
        long defenderStrength = 0;
        for (int index = 0; index < defenderLevels.length(); index++) {
            int level = defenderLevels.charAt(index) - '0';
            defenderStrength += 1L << level;
            putWord(player1 - 0xe + 2L * level, getWord(player1 - 0xe + 2L * level) + 1);
        }
        putInt(player1 + 0x11a, defenderStrength);
        putWord(player0 + 0x184, morale);
        putWord(player1 + 0x184, morale);
        if (parts.length > 9) {
            // The tenth part: the generator's three words (hexadecimal), written before the first pass, so that a scenario draws from
            // a state of its own and the table of scenarios covers more than one draw.
            int[] seed = words(parts[9]);
            putWord(STATE + RNG_0, seed[0]);
            putWord(STATE + RNG_1, seed[1]);
            putWord(STATE + RNG_2, seed[2]);
        }
        String seenA = knightToken(settlerA);
        String[] seenD = new String[settlerDs.length];
        StringBuilder start = new StringBuilder("start a=" + seenA);
        for (int index = 0; index < seenD.length; index++) {
            seenD[index] = knightToken(settlerDs[index]);
            start.append(" d").append(index == 0 ? "" : String.valueOf(index)).append("=").append(seenD[index]);
        }
        String seenCounts = knightCounts(player0) + "," + knightCounts(player1);
        String seenBuilding = hex(item + 4, 7);
        String seenRng = hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2));
        println(start + " land=" + landOf(getInt(settlerA + 4)) + "," + landOf(getInt(settlerDs[0] + 4)) + " counts=" + seenCounts
                + " morale=" + hex4(morale) + " b=" + seenBuilding + " rng=" + seenRng);
        int[] turns = new int[defenders.length + 1];
        System.arraycopy(defenders, 0, turns, 0, defenders.length);
        turns[defenders.length] = attacker;
        java.util.Arrays.sort(turns);
        int clock = 0;
        int quiet = 0;
        int last = -1;
        for (int pass = 0; pass < passes && quiet < 200; pass++) {
            clock += 8;
            putWord(STATE + CLOCK, clock);
            putInt(STATE + ELAPSED, 8);
            putWord(STATE + PHASE, (getWord(STATE + PHASE) + 1) % PHASE_COUNT);
            int[] before = {getWord(STATE + RNG_0), getWord(STATE + RNG_1), getWord(STATE + RNG_2)};
            // The settler slice 0x42f3d9 gives each settler its turn at the pass whose phase is the slot modulo 16, in the order of
            // the slots, through the turn routine 0x42fc81. The pass gives the two knights' turns alone, so no other settler draws.
            int phase = getWord(STATE + PHASE);
            for (int turn : turns) {
                if (phase < 0x20 && (turn & 15) == (phase & 15)) {
                    putInt(REGISTERS + 0x24, TABLES + 0x40000 + 16L * turn);
                    putWord(REGISTERS + 0x1c, turn);
                    putInt(REGISTERS + 0x28, layerA);
                    putInt(REGISTERS + 0x2c, layerA + (short) layerB);
                    call(0x42fc81);
                }
            }
            StringBuilder line = new StringBuilder();
            String a = knightToken(settlerA);
            if (!a.equals(seenA)) {
                line.append(" a=").append(a);
                seenA = a;
            }
            for (int index = 0; index < seenD.length; index++) {
                String d = knightToken(settlerDs[index]);
                if (!d.equals(seenD[index])) {
                    line.append(" d").append(index == 0 ? "" : String.valueOf(index)).append("=").append(d);
                    seenD[index] = d;
                }
            }
            int[] after = {getWord(STATE + RNG_0), getWord(STATE + RNG_1), getWord(STATE + RNG_2)};
            if (!java.util.Arrays.equals(before, after)) {
                // The draws of the pass: the generator's first word after each step, found by stepping the original's routine
                // (0x466ade, the step 0x44257a repeats) from the words before the pass to the words after it.
                int[] walk = before.clone();
                StringBuilder draws = new StringBuilder();
                int count = 0;
                while (!java.util.Arrays.equals(walk, after) && count < 300) {
                    step(walk);
                    draws.append(count == 0 ? "" : ",").append(hex4(walk[0]));
                    count++;
                }
                line.append(" draws=").append(java.util.Arrays.equals(walk, after) ? draws.toString() : "?");
            }
            String counts = knightCounts(player0) + "," + knightCounts(player1);
            if (!counts.equals(seenCounts)) {
                line.append(" counts=").append(counts);
                seenCounts = counts;
            }
            String now = hex(item + 4, 7);
            if (!now.equals(seenBuilding)) {
                line.append(" b=").append(now);
                seenBuilding = now;
            }
            if (line.length() > 0) {
                println("pass=" + pass + line);
                last = pass;
                quiet = 0;
            } else if (last >= 0) {
                quiet++;
            }
            afterPass(pass, clock);
        }
        // The attacker wins where its weight is still in the strength of player 0 and all the defenders' weight left player 1's.
        String winner = getInt(player0 + 0x11a) == 0 ? "defender" : getInt(player1 + 0x11a) == 0 ? "attacker" : "none";
        println("end pass=" + last + " winner=" + winner + " counts=" + knightCounts(player0) + "," + knightCounts(player1) + " b="
                + hex(item + 4, 7));
    }

    /** The state and mode bytes of a settler with its job byte, the token a capture line lists for a watched knight. */
    private String stateToken(long settler) throws Exception {
        return hex(settler, 2) + "." + hex(settler + 10, 2);
    }

    /** The words of a player block a capture line lists: see capture. */
    private String playerWords(long player) throws Exception {
        StringBuilder out = new StringBuilder("own=").append(getInt(player + 0x112)).append(" w=").append(getInt(player + 0x116))
                .append(" str=").append(getInt(player + 0x11a)).append(" cnt=");
        for (int level = 0; level < 5; level++) {
            out.append(level == 0 ? "" : ".").append(getWord(player - 0xe + 2L * level));
        }
        out.append(" adj=").append((short) getWord(player + 0x15e)).append(" tc=").append(getWord(player + 0x18)).append(".")
                .append(getWord(player + 0x2c)).append(".").append(getWord(player + 0x2e)).append(" g=")
                .append(getInt(player + 0x17c)).append(".").append(getInt(player + 0x178)).append(".").append(getInt(player + 0x180))
                .append(" m=").append(hex4(getWord(player + 0x184))).append(" gt=").append(getWord(player + 0x188)).append(" b2=")
                .append(hex(player + 2, 1));
        return out.toString();
    }

    /** The messages a player block holds (the codes at +0x1df4 and the nodes at +0x1e34) as "code:x,y", in slot order. */
    private String messagesOf(long player) throws Exception {
        int bits = getWord(STATE + 0x30);
        int width = getWord(STATE + 0x32) + 1;
        StringBuilder out = new StringBuilder();
        for (int slot = 0; slot < 64; slot++) {
            int code = emu.readMemory(toAddr(player + 0x1df4 + slot), 1)[0] & 0xff;
            if (code != 0) {
                long node = getInt(player + 0x1e34 + 4L * slot) / 4;
                out.append(out.length() == 0 ? "" : ",").append(Integer.toHexString(code)).append(":").append(node & (width - 1))
                        .append(",").append(node >> bits);
            }
        }
        return out.toString();
    }

    /** The four bytes of record A of each node within the radius of (cx,cy), keyed "x,y". */
    private java.util.Map<String, String> windowOf(int cx, int cy, int radius) throws Exception {
        int width = getWord(STATE + 0x32) + 1;
        int height = getWord(STATE + 0x34) + 1;
        int bits = getWord(STATE + 0x30);
        long layer = getInt(STATE + MAP_BUFFER);
        java.util.Map<String, String> nodes = new java.util.LinkedHashMap<>();
        for (int dy = -radius; dy <= radius; dy++) {
            for (int dx = -radius; dx <= radius; dx++) {
                int x = (cx + dx + width) % width;
                int y = (cy + dy + height) % height;
                nodes.put(x + "," + y, hex(layer + (((long) y << bits) + x) * 4, 4));
            }
        }
        return nodes;
    }

    /**
     * The owner digit (the top three bits of byte 1, 0 for nobody and 4 to 7 for the players 0 to 3) of each node of a window of
     * windowOf, the 17 rows from north to south separated by "/".
     */
    private static String ownerRows(java.util.Map<String, String> window) {
        StringBuilder out = new StringBuilder();
        int column = 0;
        int row = (int) Math.round(Math.sqrt(window.size()));
        for (String bytes : window.values()) {
            out.append(Integer.parseInt(bytes.substring(2, 4), 16) >> 5);
            if (++column == row) {
                out.append("/");
                column = 0;
            }
        }
        return out.toString();
    }

    /** The bytes that differ between two copies of one item: "offset=before>after" for each, comma separated. */
    private static String byteDiff(byte[] before, byte[] after) {
        StringBuilder out = new StringBuilder();
        for (int i = 0; i < before.length; i++) {
            if (before[i] != after[i]) {
                out.append(out.length() == 0 ? "" : ",").append(Integer.toHexString(i)).append("=")
                        .append(String.format("%02X>%02X", before[i] & 0xff, after[i] & 0xff));
            }
        }
        return out.toString();
    }

    private void buildingSlots(java.util.List<byte[]> into) throws Exception {
        into.clear();
        for (int slot = 0; slot < 32; slot++) {
            into.add(emu.readMemory(toAddr(TABLES + 0x20000 + 0x12L * slot), 0x12));
        }
    }

    /** capture:NAME:N:S0,S1,S2:L:cx,cy:BUILDINGS:ATTACKERS:PASSES[:OPTIONS]; see the header. */
    protected void capture(String rest) throws Exception {
        String[] parts = rest.split(":");
        println("# " + parts[0] + " capture:" + rest + (settingsText.isEmpty() ? "" : "#" + settingsText));
        quietPlacement = true;
        int[] size = startWorld(new String[] {parts[1], parts[2], parts[3], parts[4], ""}, "capture");
        if (size == null) {
            return;
        }
        // The state's word +0xdc points to Building_Weights (0x41e615), the table that the capture (0x4305c8) and the take-down (0x4617fd) read for
        // the weight counter +0x116; the verb's zeroed state leaves it 0, which reads every weight as 0.
        putInt(STATE + 0xdc, 0x41e615L);
        secondParty("capture", new String[] {parts[1], parts[2], parts[3], parts[4], parts[5]});
        standStores(true);
        int width = getWord(STATE + 0x32) + 1;
        int bits = getWord(STATE + 0x30);
        long layerA = getInt(STATE + MAP_BUFFER);
        int layerB = getWord(STATE + 0x36);
        long mask = getInt(STATE);
        long player0 = PLAYERS + 0x1000;
        long player1 = PLAYERS + 0x3000;
        java.util.List<String> options = java.util.Arrays.asList(parts.length > 8 ? parts[8].split(",") : new String[0]);
        int passes = Integer.parseInt(parts[7]);
        java.util.TreeMap<Integer, String> watched = new java.util.TreeMap<>();
        String[] built = parts[5].split(";");
        long target = 0;
        long targetFlagNode = 0;
        int targetX = 0;
        int targetY = 0;
        for (int index = 0; index < built.length; index++) {
            String[] fields = built[index].split(",");
            int x = Integer.parseInt(fields[0]);
            int y = Integer.parseInt(fields[1]);
            long node = ((((long) y) << bits) + x) * 4;
            long item = TABLES + 0x20000 + 0x12L * getWord(layerA + layerB + node);
            if (index == 0) {
                target = item;
                targetX = x;
                targetY = y;
                targetFlagNode = (getInt(item) + getInt(STATE + 8)) & mask;
            }
            String keep = fields.length > 3 ? fields[3] : index == 0 ? "0" : "all";
            if (!keep.equals("all")) {
                trimKnights(item, keep.equals("e") ? 0 : Integer.parseInt(keep), false);
                if (keep.equals("e")) {
                    emu.writeMemory(toAddr(item + 5), new byte[] {(byte) (emu.readMemory(toAddr(item + 5), 1)[0] & ~0x10)});
                }
            }
            if (fields.length > 4) {
                emu.writeMemory(toAddr(item + 9), new byte[] {(byte) (Integer.parseInt(fields[4]) << 4)});
            }
            for (int slot = getWord(item + 10); slot != 0; slot = getWord(TABLES + 0x40000 + 16L * slot + 0xe)) {
                long settler = TABLES + 0x40000 + 16L * slot;
                putWord(settler + 2, 60000);
                watched.put(slot, "k" + slot);
            }
        }
        // The launch sets bit 0 of byte 12 of the target's item (0x44b279).
        emu.writeMemory(toAddr(target + 0xc), new byte[] {(byte) (emu.readMemory(toAddr(target + 0xc), 1)[0] | 1)});
        if (options.contains("own")) {
            emu.writeMemory(toAddr(target + 4), new byte[] {(byte) (emu.readMemory(toAddr(target + 4), 1)[0] & ~3)});
        }
        if (options.contains("worker")) {
            // Bit 6 of byte 5, the worker inside, which the first knight's entry sets in a game that plays (0x43d6e9) and the placement of the
            // mission start leaves clear; the tail of the military handler reads it.
            emu.writeMemory(toAddr(target + 5), new byte[] {(byte) (emu.readMemory(toAddr(target + 5), 1)[0] | 0x40)});
        }
        if (options.contains("burn")) {
            emu.writeMemory(toAddr(target + 5), new byte[] {(byte) (emu.readMemory(toAddr(target + 5), 1)[0] | 0x20)});
        }
        for (String option : options) {
            if (option.equals("computer")) {
                // Bits 7 and 6 of byte 2 of player 0's block, the conqueror's: a computer player (0x430b9b tests bit 7).
                emu.writeMemory(toAddr(player0 + 2), new byte[] {(byte) (emu.readMemory(toAddr(player0 + 2), 1)[0] | 0xc0)});
            }
            if (option.equals("computer") || option.equals("clist")) {
                // The list's entries are empty (negative) where the game's setup has run; the verb's zeroed block has none.
                for (int i = 0; i < 8; i++) {
                    putInt(player0 + 0x1bc + 4L * i, 0xffffffffL);
                }
            }
            if (option.startsWith("fill=")) {
                emu.writeMemory(toAddr(target + 8), new byte[] {(byte) (Integer.parseInt(option.substring(5)) << 4)});
            }
            if (option.startsWith("p0b=")) {
                // p0b=OFFSET/VALUE: a byte of player 0's block, as the settings controls write the occupation bytes at -4 to -1.
                String[] set = option.substring(4).split("/");
                emu.writeMemory(toAddr(player0 + Integer.parseInt(set[0])), new byte[] {(byte) Integer.parseInt(set[1])});
            }
        }
        int homeX = -1;
        int homeY = -1;
        for (String option : options) {
            if (option.startsWith("home=")) {
                String[] home = option.substring(5).split("/");
                homeX = Integer.parseInt(home[0]);
                homeY = Integer.parseInt(home[1]);
                int type = Integer.parseInt(home[2]);
                int sent = Integer.parseInt(home[3]);
                putInt(REGISTERS + 0x30, player0);
                putWord(player0 + 0xfc, homeX);
                putWord(player0 + 0xfe, homeY);
                putWord(STATE + 0x27a, type);
                call(0x44b6e6);
                call(0x41f2d2);
                long item = getInt(REGISTERS + 0x20);
                int room = type == 11 ? 3 : type == 21 ? 6 : 12;
                trimKnights(item, room - sent, true);
                emu.writeMemory(toAddr(item + 8), new byte[] {(byte) (((room - sent) << 4) | sent)});
            }
        }
        String[] attackers = parts[6].equals("-") ? new String[0] : parts[6].split(";");
        for (int index = 0; index < attackers.length; index++) {
            String[] fields = attackers[index].split("@");
            int level = Integer.parseInt(fields[0]);
            long node = targetFlagNode;
            int slot;
            if (fields.length == 1) {
                slot = newKnight(0, level, node, 0, 0, 0x34);
            } else {
                int walk = Integer.parseInt(fields[1]);
                node = (targetFlagNode - 4L * walk) & mask;
                slot = newKnight(0, level, node, walk, 0, 0x35);
            }
            putWord(layerA + layerB + node + 2, slot);
            watched.put(slot, index == 0 ? "a" : "a" + index);
        }
        java.util.Map<String, String> worldBefore = windowOf(targetX, targetY, 8);
        java.util.List<byte[]> buildingsBefore = new java.util.ArrayList<>();
        buildingSlots(buildingsBefore);
        byte[][] flagsBefore = new byte[32][];
        long flagTable = getInt(STATE + 0x98);
        for (int slot = 0; slot < 32; slot++) {
            flagsBefore[slot] = emu.readMemory(toAddr(flagTable + 0x46L * slot), 0x46);
        }
        byte[][] settlersBefore = new byte[128][];
        for (int slot = 0; slot < 128; slot++) {
            settlersBefore[slot] = emu.readMemory(toAddr(TABLES + 0x40000 + 16L * slot), 16);
        }
        StringBuilder start = new StringBuilder("start");
        java.util.Map<Integer, String> seen = new java.util.HashMap<>();
        for (var entry : watched.entrySet()) {
            String token = stateToken(TABLES + 0x40000 + 16L * entry.getKey());
            seen.put(entry.getKey(), token);
            start.append(" ").append(entry.getValue()).append("=").append(entry.getKey()).append("@").append(token);
        }
        println(start.toString());
        println("start p0=" + playerWords(player0) + " p1=" + playerWords(player1) + " res1=" + getInt(STATE + 0x4c) + " dist="
                + distances() + " b=" + hex(target + 4, 14));
        println("start rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2)));
        TakeDown down = options.contains("end") || options.stream().anyMatch(option -> option.startsWith("down@"))
                ? new TakeDown(options, target, targetX, targetY, bits, layerA + layerB) : null;
        if (down != null) {
            println("start down " + down.describe());
        }
        StringBuilder placed = new StringBuilder("start bld=");
        for (int slot = 0; slot < 32; slot++) {
            long item = TABLES + 0x20000 + 0x12L * slot;
            if (emu.readMemory(toAddr(item + 4), 1)[0] != 0) {
                placed.append(placed.length() == 10 ? "" : " ").append(slot).append(":").append(hex(item, 18));
            }
        }
        println(placed.toString());
        int clock = 0;
        int quiet = 0;
        int last = -1;
        for (int pass = 0; pass < passes && quiet < 600; pass++) {
            clock += 8;
            putWord(STATE + CLOCK, clock);
            putInt(STATE + ELAPSED, 8);
            putWord(STATE + PHASE, (getWord(STATE + PHASE) + 1) % PHASE_COUNT);
            int phase = getWord(STATE + PHASE);
            if (down != null) {
                down.pass = pass;
            }
            for (String option : options) {
                if (option.equals("raze@" + pass)) {
                    putInt(REGISTERS, homeX);
                    putInt(REGISTERS + 4, homeY);
                    call(0x4617fd);
                }
                if (option.startsWith("down@" + pass + "=")) {
                    String[] node = option.substring(option.indexOf('=') + 1).split("/");
                    putInt(REGISTERS, Integer.parseInt(node[0]));
                    putInt(REGISTERS + 4, Integer.parseInt(node[1]));
                    call(0x4617fd);
                }
            }
            for (int turn : watched.keySet()) {
                if (phase < 0x20 && (turn & 15) == (phase & 15)) {
                    putInt(REGISTERS + 0x24, TABLES + 0x40000 + 16L * turn);
                    putWord(REGISTERS + 0x1c, turn);
                    putInt(REGISTERS + 0x28, layerA);
                    putInt(REGISTERS + 0x2c, layerA + (short) layerB);
                    call(0x42fc81);
                }
            }
            StringBuilder line = new StringBuilder();
            for (var entry : watched.entrySet()) {
                String token = stateToken(TABLES + 0x40000 + 16L * entry.getKey());
                if (!token.equals(seen.get(entry.getKey()))) {
                    line.append(" ").append(entry.getValue()).append("=").append(token);
                    seen.put(entry.getKey(), token);
                }
            }
            if (line.length() > 0) {
                println("pass=" + pass + line);
                last = pass;
                quiet = 0;
            } else if (last >= 0) {
                quiet++;
            }
        }
        if (down != null) {
            clock = down.finish(options.contains("end"), clock);
        }
        int full = 0;
        for (String option : options) {
            if (option.startsWith("full=")) {
                full = Integer.parseInt(option.substring(5));
            }
        }
        String seenFull = null;
        for (int pass = 0; pass < full; pass++) {
            clock += 8;
            simulationPass(clock);
            String now = attackState(false) + " b=" + hex(target + 4, 14) + " q=" + hex(flagTable + 0x46L
                    * getWord(layerA + layerB + targetFlagNode) + 0x42, 4)
                    + (options.contains("gtrace") ? " p0g=" + getInt(player0 + 0x17c) + "." + getInt(player0 + 0x178) + "."
                            + getInt(player0 + 0x180) + "." + getWord(player0 + 0x188) + "." + hex4(getWord(player0 + 0x184))
                            + " ph=" + getWord(STATE + PHASE) : "");
            if (!now.equals(seenFull)) {
                println("full=" + pass + " " + now);
                seenFull = now;
            }
        }
        println("end pass=" + last + " p0=" + playerWords(player0) + " p1=" + playerWords(player1) + " res1=" + getInt(STATE + 0x4c)
                + " dist=" + distances() + " b=" + hex(target + 4, 14));
        java.util.Map<String, String> worldAfter = windowOf(targetX, targetY, 8);
        if (options.contains("computer") || options.contains("clist")) {
            // The conqueror's list of captured flags (+0x1bc, eight entries of the column and the row words) and the node of the target's flag.
            StringBuilder captured = new StringBuilder("clist=");
            for (int i = 0; i < 8; i++) {
                captured.append(i == 0 ? "" : ";").append(getWord(player0 + 0x1bc + 4L * i)).append(",").append(getWord(player0 + 0x1be + 4L * i));
            }
            println(captured.toString());
        }
        println("owners0=" + ownerRows(worldBefore));
        println("owners1=" + ownerRows(worldAfter));
        StringBuilder world = new StringBuilder("world=");
        for (var entry : worldAfter.entrySet()) {
            String before = worldBefore.get(entry.getKey());
            String after = entry.getValue();
            // The owner bits (the top three bits of byte 1) are listed by owners0 and owners1; here the rest of the four bytes.
            if (!before.substring(0, 2).equals(after.substring(0, 2)) || !before.substring(4).equals(after.substring(4))
                    || ((Integer.parseInt(before.substring(2, 4), 16) ^ Integer.parseInt(after.substring(2, 4), 16)) & 0x1f) != 0) {
                world.append(world.length() == 6 ? "" : " ").append(entry.getKey()).append(":").append(before).append(">").append(after);
            }
        }
        println(world.toString());
        java.util.List<byte[]> buildingsAfter = new java.util.ArrayList<>();
        buildingSlots(buildingsAfter);
        StringBuilder changedBuildings = new StringBuilder("bld=");
        for (int slot = 0; slot < 32; slot++) {
            String diff = byteDiff(buildingsBefore.get(slot), buildingsAfter.get(slot));
            if (!diff.isEmpty()) {
                changedBuildings.append(changedBuildings.length() == 4 ? "" : " ").append(slot).append(":").append(diff);
            }
        }
        println(changedBuildings.toString());
        StringBuilder changedFlags = new StringBuilder("flag=");
        for (int slot = 0; slot < 32; slot++) {
            String diff = byteDiff(flagsBefore[slot], emu.readMemory(toAddr(flagTable + 0x46L * slot), 0x46));
            if (!diff.isEmpty()) {
                changedFlags.append(changedFlags.length() == 5 ? "" : " ").append(slot).append(":").append(diff);
            }
        }
        println(changedFlags.toString());
        println("msg0=" + messagesOf(player0));
        println("msg1=" + messagesOf(player1));
        StringBuilder fin = new StringBuilder("fin=");
        for (var entry : watched.entrySet()) {
            fin.append(fin.length() == 4 ? "" : " ").append(entry.getValue()).append("=").append(hex(TABLES + 0x40000 + 16L * entry.getKey(), 16));
        }
        println(fin.toString());
        StringBuilder others = new StringBuilder("set=");
        for (int slot = 0; slot < 128; slot++) {
            byte[] now = emu.readMemory(toAddr(TABLES + 0x40000 + 16L * slot), 16);
            if (!watched.containsKey(slot) && !java.util.Arrays.equals(now, settlersBefore[slot])) {
                others.append(others.length() == 4 ? "" : " ").append(slot).append(":").append(hex(TABLES + 0x40000 + 16L * slot, 16));
            }
        }
        println(others.toString());
    }

    /**
     * The knights of the table (jobs 22 to 26) as "slot:player.job.timer.stamp.state" with the timer (the word at 2), the stamp (the word at 8),
     * and the state (byte 10) in hex, in slot order: the words the promotion draw of a knight waiting in a castle reads.
     */
    private String knightTimers() throws Exception {
        StringBuilder out = new StringBuilder();
        for (int s = 0; s < getWord(STATE + 0x262); s++) {
            if (!slotUsed(getInt(STATE + 0xac), s)) {
                continue;
            }
            long settler = TABLES + 0x40000 + 16L * s;
            int first = emu.readMemory(toAddr(settler), 1)[0] & 0xff;
            int job = (first & 0x7c) >> 2;
            if (job >= 22 && job <= 26) {
                out.append(out.length() == 0 ? "" : ",").append(s).append(":").append(first & 3).append(".").append(job).append(".")
                        .append(hex4(getWord(settler + 2))).append(".").append(hex4(getWord(settler + 8))).append(".").append(hex(settler + 10, 1));
            }
        }
        return out.length() == 0 ? "-" : out.toString();
    }

    /** "slot:job.state" of a settler of the table. */
    private String settlerToken(int slot) throws Exception {
        long settler = TABLES + 0x40000 + 16L * slot;
        return slot + ":" + ((emu.readMemory(toAddr(settler), 1)[0] & 0x7c) >> 2) + "." + hex(settler + 10, 1);
    }

    /** The goods of a storage item with a count: "entry=count" for each of the 26 words from +6. */
    private String stockOf(long storage) throws Exception {
        StringBuilder out = new StringBuilder();
        for (int entry = 0; entry < 26; entry++) {
            int count = getWord(storage + 6 + 2L * entry);
            if (count != 0) {
                out.append(out.length() == 0 ? "" : "+").append(entry).append("=").append(count);
            }
        }
        return out.length() == 0 ? "-" : out.toString();
    }

    /** What a take-down line says of a player: the strength (+0x11a), the castle bit (byte 2 bit 0), and each job's count. */
    private String playerLine(int owner, long player) throws Exception {
        StringBuilder jobs = new StringBuilder();
        for (int job = 0; job <= 26; job++) {
            int count = getWord(jobCount(player, job));
            if (count != 0) {
                jobs.append(jobs.length() == 0 ? "" : "+").append(job).append("=").append(count);
            }
        }
        return "p" + owner + "=str=" + getInt(player + 0x11a) + " castle=" + (emu.readMemory(toAddr(player + 2), 1)[0] & 1) + " jobs="
                + (jobs.length() == 0 ? "-" : jobs);
    }

    /**
     * The take-down of a castle or a storehouse that capture reports (the options end and down@PASS=X,Y): the building reported is the one
     * the first down option names, else the capture's target. It watches the castle branch of Building_Remove (0x4617fd): the weight a knight
     * takes off the strength (0x461bdf) and the free of a settler (0x461c12).
     */
    private final class TakeDown {
        int pass;
        private final long node;
        private final int slot;
        private final int owner;
        private final long player;
        private final long storage;
        private final String inside;
        private final java.util.List<Integer> insideSlots = new java.util.ArrayList<>();
        private final java.util.List<String> freed = new java.util.ArrayList<>();
        private long weight;
        private final boolean rngTrace;
        private final boolean heightTrace;
        private final int centerX;
        private final int centerY;

        TakeDown(java.util.List<String> options, long target, int targetX, int targetY, int bits, long detail) throws Exception {
            rngTrace = options.contains("rng");
            heightTrace = options.contains("ground");
            int x = targetX;
            int y = targetY;
            for (String option : options) {
                if (option.startsWith("down@")) {
                    String[] at = option.substring(option.indexOf('=') + 1).split("/");
                    x = Integer.parseInt(at[0]);
                    y = Integer.parseInt(at[1]);
                    break;
                }
            }
            node = (((long) y << bits) + x) * 4;
            centerX = x;
            centerY = y;
            slot = getWord(detail + node);
            long item = TABLES + 0x20000 + 0x12L * slot;
            int type = emu.readMemory(toAddr(item + 4), 1)[0] & 0xfc;
            owner = emu.readMemory(toAddr(item + 4), 1)[0] & 3;
            player = getInt(STATE + 0x64 + 4L * owner);
            storage = (type == 0x60 || type == 0x28) && (emu.readMemory(toAddr(item + 5), 1)[0] & 0x10) != 0 ? getInt(item + 0xe) : 0;
            long bitmap = getInt(STATE + 0xac);
            StringBuilder here = new StringBuilder();
            for (int s = 0; s < getWord(STATE + 0x262); s++) {
                if (slotUsed(bitmap, s) && getInt(TABLES + 0x40000 + 16L * s + 4) == node) {
                    insideSlots.add(s);
                    here.append(here.length() == 0 ? "" : ",").append(settlerToken(s));
                }
            }
            inside = here.length() == 0 ? "-" : here.toString();
            watches.put(0x461bdfL, () -> weight = emu.readRegister("EAX").longValue() & 0xffffffffL);
            watches.put(0x461c12L, () -> {
                long settler = getInt(REGISTERS + 0x24);
                int freedSlot = (int) ((settler - TABLES - 0x40000) / 16);
                freed.add(settlerToken(freedSlot).split("\\.")[0] + ":w=" + weight + "@" + pass);
                weight = 0;
            });
        }

        String describe() throws Exception {
            return "building=" + slot + " store=" + (storage == 0 ? "-" : stockOf(storage)) + " inside=" + inside + " res1="
                    + getInt(STATE + 0x4c) + " " + playerLine(owner, player);
        }

        /** Prints the take-down; with end, runs passes of the whole simulation until the building's slot is free, and prints that. */
        int finish(boolean end, int clock) throws Exception {
            watches.clear();
            StringBuilder escaped = new StringBuilder();
            for (int s : insideSlots) {
                if (slotUsed(getInt(STATE + 0xac), s)) {
                    escaped.append(escaped.length() == 0 ? "" : ",").append(settlerToken(s));
                }
            }
            println("down freed=" + (freed.isEmpty() ? "-" : String.join(",", freed)) + " escaped=" + (escaped.length() == 0 ? "-" : escaped)
                    + " res1=" + getInt(STATE + 0x4c) + " " + playerLine(owner, player));
            if (rngTrace) {
                println("down rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2))
                        + " clock=" + clock + " knights=" + knightTimers());
            }
            if (heightTrace) {
                StringBuilder rows = new StringBuilder();
                StringBuilder objects = new StringBuilder();
                int column = 0;
                for (String bytes : windowOf(centerX, centerY, 8).values()) {
                    rows.append(Integer.toString(Integer.parseInt(bytes.substring(2, 4), 16) & 0x1f, 32).toUpperCase());
                    objects.append(String.format("%02X", Integer.parseInt(bytes.substring(6, 8), 16) & 0x7f));
                    if (++column % 17 == 0) {
                        rows.append("/");
                        objects.append("/");
                    }
                }
                println("down heights=" + rows);
                println("down objects=" + objects);
            }
            if (!end) {
                return clock;
            }
            int passes = 0;
            while (slotUsed(getInt(STATE + 0xa8), slot) && passes < 3000) {
                clock += 8;
                simulationPass(clock);
                passes++;
            }
            StringBuilder after = new StringBuilder();
            for (int s : insideSlots) {
                after.append(after.length() == 0 ? "" : ",").append(slotUsed(getInt(STATE + 0xac), s) ? settlerToken(s) : s + ":gone");
            }
            println("burned passes=" + passes + " slot=" + (slotUsed(getInt(STATE + 0xa8), slot) ? "used" : "free") + " settlers="
                    + (after.length() == 0 ? "-" : after) + " " + playerLine(owner, player)
                    + (rngTrace ? " rng=" + hex4(getWord(STATE + RNG_0)) + "," + hex4(getWord(STATE + RNG_1)) + "," + hex4(getWord(STATE + RNG_2)) : ""));
            return clock;
        }
    }

    /**
     * Cuts the knights of a building's list to the first KEEP from its head: the others' records are cleared and the list ends at the last
     * kept one. The building's byte 8 then holds KEEP knights inside, or, with outside, is left to the caller.
     */
    private void trimKnights(long item, int keep, boolean outside) throws Exception {
        int slot = getWord(item + 10);
        for (int index = 0; slot != 0; index++) {
            long settler = TABLES + 0x40000 + 16L * slot;
            int next = getWord(settler + 0xe);
            if (index < keep) {
                if (index == keep - 1) {
                    putWord(settler + 0xe, 0);
                }
            } else {
                emu.writeMemory(toAddr(settler), new byte[16]);
            }
            slot = next;
        }
        if (keep == 0) {
            putWord(item + 10, 0);
        }
        if (!outside) {
            emu.writeMemory(toAddr(item + 8), new byte[] {(byte) (keep << 4)});
        }
    }

    /** The words of the attack window after the click: see attack. */
    private String windowWords(int sound, long view, long player) throws Exception {
        return sound + "," + getWord(view + 0x70) + "," + getWord(player + 0x134) + "," + getWord(player + 0x136) + ","
                + getWord(player + 0x128) + "," + getWord(player + 0x12a) + "," + getWord(player + 0x12c) + ","
                + getWord(player + 0x12e) + "," + getWord(player + 0x130) + "," + getWord(player + 0x132);
    }

    /**
     * b8= the byte 8 of each military building of player 0 in table order, and kn= the 16 bytes of each settler of player 0 that is no
     * knight inside a building (state 0x46 to 0x48 or 0x4b) and no settler at rest (state 0), in table order; with launched only the
     * settlers in state 0x41.
     */
    private String attackState(boolean launched) throws Exception {
        StringBuilder buildings = new StringBuilder();
        for (int slot = 0; slot < 32; slot++) {
            long item = TABLES + 0x20000 + 0x12L * slot;
            int type = emu.readMemory(toAddr(item + 4), 1)[0] & 0xff;
            if ((type & 3) == 0 && ((type & 0xfc) == 0x2c || (type & 0xfc) == 0x54 || (type & 0xfc) == 0x58)) {
                buildings.append(buildings.length() == 0 ? "" : ",").append(hex(item + 8, 1));
            }
        }
        StringBuilder knights = new StringBuilder();
        for (int slot = 0; slot < 128; slot++) {
            long settler = TABLES + 0x40000 + 16L * slot;
            byte[] bytes = emu.readMemory(toAddr(settler), 16);
            int job = (bytes[0] & 0xff) >> 2;
            int state = bytes[10] & 0xff;
            boolean knight = (bytes[0] & 3) == 0 && job >= 22 && job <= 26 && getWord(settler + 4) != 0;
            boolean inside = state == 0x46 || state == 0x47 || state == 0x48 || state == 0x4b || state == 0;
            if (knight && (launched ? state == 0x41 : !inside)) {
                knights.append(knights.length() == 0 ? "" : ",").append(hex(settler, 16)).append("@").append(slot);
            }
        }
        return "b8=" + buildings + " kn=" + knights;
    }

    /** The passes of mission (the seventh part) with the SETs of the eighth; see the header. */
    private void secondPartyPasses(String label, String[] parts) throws Exception {
        long player1 = PLAYERS + 0x3000;
        int passes = parts.length > 6 && !parts[6].isEmpty() ? Integer.parseInt(parts[6]) : 0;
        String[] sets = parts.length > 7 && !parts[7].isEmpty() ? parts[7].split(";") : new String[0];
        String seenState = null;
        int clock = 0;
        for (int pass = -1; pass < passes; pass++) {
            for (String text : sets) {
                // pw@PASS,OFFSET,VALUE writes player 1's word at +OFFSET (decimal, negative for the occupation bytes at -4 to -1) before
                // the pass, as a click of the Settings controls writes a player's bytes.
                if (pass >= 0 && text.startsWith("pw@")) {
                    String[] word = text.substring(3).split(",");
                    if (pass == Integer.parseInt(word[0])) {
                        putWord(player1 + Integer.parseInt(word[1]), Integer.parseInt(word[2]));
                    }
                }
            }
            if (pass >= 0) {
                clock += 8;
                simulationPass(clock);
            }
            String state = secondPartyState();
            if (!state.equals(seenState)) {
                println("EMU " + label + " pass=" + (pass < 0 ? "start" : String.valueOf(pass)) + " " + state);
                seenState = state;
            }
        }
    }

    /**
     * Where the passes of mission leave player 1's military buildings: byte 8 of each item (the knights on the way in its low nibble,
     * inside in its high nibble, b8=) and the state and mode bytes (+0xa, +0xb) of every settler of player 1 (the player bits of byte 0 are
     * 1), in table order (kn=), each as four hexadecimal digits.
     */
    private String secondPartyState() throws Exception {
        StringBuilder buildings = new StringBuilder();
        for (int slot = 0; slot < 32; slot++) {
            long item = TABLES + 0x20000 + 0x12L * slot;
            int type = emu.readMemory(toAddr(item + 4), 1)[0] & 0xff;
            if ((type & 3) == 1 && ((type & 0xfc) == 0x2c || (type & 0xfc) == 0x54 || (type & 0xfc) == 0x58)) {
                buildings.append(buildings.length() == 0 ? "" : ",").append(hex(item + 8, 1));
            }
        }
        StringBuilder knights = new StringBuilder();
        for (int slot = 0; slot < 128; slot++) {
            long settler = TABLES + 0x40000 + 16L * slot;
            if ((emu.readMemory(toAddr(settler), 1)[0] & 3) == 1 && getWord(settler + 4) != 0) {
                knights.append(knights.length() == 0 ? "" : ",").append(hex(settler + 10, 2));
            }
        }
        return "b8=" + buildings + " kn=" + knights;
    }

    /**
     * The enemy distance of every castle and military building in the building table, in table order: the two low bits of
     * item byte 5 for each item whose type byte (without the player bits) is the guard hut, watchtower, large castle, or
     * a castle (finished or under construction), the types 0x45f154 rescans.
     */
    private String distances() throws Exception {
        StringBuilder out = new StringBuilder();
        for (int slot = 0; slot < 32; slot++) {
            long item = TABLES + 0x20000 + 0x12L * slot;
            int type = emu.readMemory(toAddr(item + 4), 1)[0] & 0xfc;
            if (type == 0x2c || type == 0x54 || type == 0x58 || type == 0x60 || type == 0xe0) {
                out.append(out.length() == 0 ? "" : ",").append(emu.readMemory(toAddr(item + 5), 1)[0] & 3);
            }
        }
        return out.toString();
    }

    /**
     * offsets:N:S0,S1,S2: the 295 masked node offsets that Map_BuildNeighborOffsets (0x41f6a5) builds from the spiral table on the map
     * of the size N (the dwords at +0xc4, in node units: the byte offset divided by 4), each as a signed number of nodes from the node
     * itself, and the map's width, for investigations (docs/rules/military-buildings.md, "The enemy distance").
     */
    private void offsets(String rest) throws Exception {
        String[] parts = rest.split(":", 2);
        int[] size = generate(parts[0] + ":" + parts[1], false);
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        StringBuilder out = new StringBuilder();
        for (int i = 0; i < 295; i++) {
            out.append(i == 0 ? "" : ",").append(getInt(OFFSETS + 4L * i) / 4);
        }
        println("EMU offsets width=" + size[1] + " height=" + size[2] + " nodes=" + out);
    }

    /** The territory update on an empty map with the buildings the steps write; see the header. */
    private void territory(String rest) throws Exception {
        String[] parts = rest.split(":", 3);
        int[] size = generate(parts[0] + ":" + parts[1], false);
        int width = size[1];
        int height = size[2];
        int bytes = height * 8 * width;
        putInt(STATE + OFFSETS_POINTER, OFFSETS);
        call(0x41f6a5);
        putInt(STATE + 0x64, PLAYERS + 0x1000);
        putInt(STATE + 0x68, PLAYERS + 0x3000);
        putInt(STATE + 0x6c, PLAYERS + 0x5000);
        putInt(STATE + 0x70, PLAYERS + 0x7000);
        putInt(STATE + 0x78, PLAYERS + 0x9000);
        putInt(STATE + 0x7c, PLAYERS + 0x9400);
        putInt(STATE + 0x9c, TABLES + 0x20000);
        long scratch = TABLES + 0x78000;
        putInt(STATE + 0xbc, scratch);
        zero(PLAYERS, 0xa000);
        zero(TABLES, 0x80000);
        emu.writeMemory(toAddr(MAP), new byte[bytes]);
        long[] counts = new long[4];
        int slot = 0;
        byte[] owners = new byte[width * height];
        for (String step : parts[2].split(";")) {
            String[] kind = step.split(":");
            String[] fields = kind[1].split(",");
            int x = Integer.parseInt(fields[0]);
            int y = Integer.parseInt(fields[1]);
            long a = MAP + (long) y * 8 * width + (long) x * 4;
            if (kind[0].equals("b")) {
                int type = Integer.parseInt(fields[2], 16);
                int player = Integer.parseInt(fields[3]);
                int state = Integer.parseInt(fields[4], 16);
                boolean site = fields.length > 5;
                long item = TABLES + 0x20000 + 0x12L * slot;
                int code = type == 0x18 ? 4 : type == 0xb ? 2 : 3;
                emu.writeMemory(toAddr(a + 3), new byte[] {(byte) code});
                emu.writeMemory(toAddr(a), new byte[] {(byte) (emu.readMemory(toAddr(a), 1)[0] | 0x42)});
                emu.writeMemory(toAddr(a + 4L * width), new byte[] {(byte) slot});
                emu.writeMemory(toAddr(item + 4), new byte[] {(byte) ((type << 2) | player | (site ? 0x80 : 0))});
                emu.writeMemory(toAddr(item + 5), new byte[] {(byte) state});
                slot++;
            } else {
                zero(scratch, 0x500);
                putWord(REGISTERS, x);
                putWord(REGISTERS + 4, y);
                call(0x45e375);
                StringBuilder changed = new StringBuilder();
                for (int ty = 0; ty < height; ty++) {
                    for (int tx = 0; tx < width; tx++) {
                        int owner = emu.readMemory(toAddr(MAP + (long) ty * 8 * width + (long) tx * 4 + 1), 1)[0] & 0xe0;
                        if (owner != (owners[ty * width + tx] & 0xff)) {
                            owners[ty * width + tx] = (byte) owner;
                            changed.append(changed.length() == 0 ? "" : ";").append(tx).append(",").append(ty)
                                    .append(":").append(owner == 0 ? 0 : (owner >> 5));
                        }
                    }
                }
                for (int i = 0; i < 4; i++) {
                    counts[i] = getInt(PLAYERS + 0x1000 + 0x2000L * i + 0x112);
                }
                println("EMU territory size=" + size[0] + " update=" + x + "," + y + " counts=" + counts[0] + ","
                        + counts[1] + "," + counts[2] + "," + counts[3] + " changed=" + changed);
            }
        }
    }

    /** Builds the spiral table and prints its entries and the object size table (a small view, not the bytes). */
    private void tables() throws Exception {
        prepare();
        putInt(STATE + OBJECT_SIZES_POINTER, OBJECT_SIZES);
        call(SPIRAL_BUILDER);
        long pointer = 0;
        byte[] raw = emu.readMemory(toAddr(STATE + SPIRAL_POINTER), 4);
        for (int i = 3; i >= 0; i--) {
            pointer = (pointer << 8) | (raw[i] & 0xff);
        }
        // The passes index at most 255 (a draw masked with 0xff, or a count of 256); the later entries are not used.
        int entries = 256;
        byte[] bytes = emu.readMemory(toAddr(pointer), entries * 2);
        long hash = 0xcbf29ce484222325L;
        StringBuilder head = new StringBuilder();
        for (int i = 0; i < bytes.length; i++) {
            hash = (hash ^ (bytes[i] & 0xff)) * 0x100000001b3L;
        }
        // Entry 0 is the center; each later group of six entries is the six rotations of its first entry (the seed).
        for (int i = 0; i < 43; i++) {
            head.append(" ").append(bytes[2 * (6 * i + 1)]).append(",").append(bytes[2 * (6 * i + 1) + 1]);
        }
        println("EMU tables spiral=" + String.format("%016X", hash) + " seeds=" + head);
        byte[] sizes = emu.readMemory(toAddr(OBJECT_SIZES), 128);
        StringBuilder large = new StringBuilder();
        for (int i = 0; i < 128; i++) {
            if ((sizes[i] & 0xff) > 1) {
                large.append(" ").append(i);
            }
        }
        println("EMU tables large=" + large);
        StringBuilder runs = new StringBuilder();
        for (int first = 0; first < 128; ) {
            int last = first;
            while (last + 1 < 128 && sizes[last + 1] == sizes[first]) {
                last++;
            }
            runs.append(" ").append(first).append("-").append(last).append("=").append(sizes[first] & 0xff);
            first = last + 1;
        }
        println("EMU tables sizeruns=" + runs.toString().trim());
    }
}
