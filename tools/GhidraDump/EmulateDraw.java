// Runs the settler draw path of Siedler1.exe in Ghidra's emulator and prints what it draws. It extends
// EmulateMapStart.java (the harness of ADR 0008), whose verbs set up the game, and adds the verb draw. Run it through
// emulate.py (see README.md), which picks this script for draw: and passes the install folder in EMU_GAME.
//
//   draw:WINDOWS:CX,CY:VERB:ARGS...
//                            VERB:ARGS is a command of carrier, wood, goods, home, remove, construct, fight, or attack (EmulateMapStart.java): the same game
//                            and the same passes. After each pass from the first of WINDOWS (FROM-TO,FROM-TO,..., pass numbers from
//                            0, both ends included) the verb runs the original's settler draw path as the main loop 0x425a10
//                            does after the simulation: the view pass 0x42f4f1 (each settler on a shown tile takes one
//                            more turn, 0x42fc81, and its draw record is built by 0x42f512 and 0x43f537 through the job's
//                            figure handler), then for each row of the view 0x44ffe7 draws the row's records through
//                            0x406610. The passes before the first window run without the view, as the verbs above do; the
//                            view then looks on to the end, so a settler in it takes a turn every pass, and the windows
//                            pick the passes the recording keeps.
//                            The view is the single 640 by 480 view of 0x4200b6 (38 columns, 28 rows, offsets 0x10 and
//                            0x0e) looking at the node CX,CY; its screen origin is set so a drawn position is the node's map
//                            pixel (32 * x - 16 * y, 20 * y) plus the 0x10 and 8 that 0x44ffe7 adds. A line per pass in a
//                            window lists the clock, the 16 bytes of each settler whose bytes changed since the line before
//                            and the height byte of its node (s<slot>=bytes/height), and what the pass drew (d=): for each
//                            settler record, in the order of the rows and of the records in a row, the settler's slot and the
//                            sprites 0x406610 blits, as slot:entry/colour/x,y;... with the colour -1 for a sprite blitted as
//                            it is (0x405590) and the palette index for a colour overlay (0x405880); records are separated
//                            by |. For each settler drawn, t<slot>= gives the timer and the stamp (the words at 2 and 8) it held
//                            before the view pass gave it its turn. The shadow before each settler (0x4061a0) and the sound
//                            request (0x44fe13) are skipped.
//                            The run fails, and prints no line, where a pass of a window draws no settler or no window pass
//                            is reached.
//   draw:WINDOWS:CX,CY/PLAYER:VERB:ARGS...
//                            the same, with the player bits of every settler item (bits 0 and 1 of byte 0) set to PLAYER (1 to 3) before
//                            each view pass of a window, so the draw path reads settlers of that player. The verbs' game has no settler
//                            of another player than 0, so the recording shows what 0x44ffe7 does with the player bits of a settler.
//   draw:WINDOWS:site@X,Y:VERB:ARGS...
//                            the same game and passes, but each pass of a window draws the building of the node X,Y alone, as the
//                            row draw 0x44d5b4 does for an object code of 2 or 3: 0x44e329, which reaches the draw of a building
//                            under construction (0x44fa79). A line lists the building's 18 bytes (b=) and the calls the draw made (d=,
//                            drawSite below). The run fails where a pass of a window draws nothing at the node.
//   draw:WINDOWS:waiting@CX,CY[/PLAYER]:VERB:ARGS...
//                            as draw:WINDOWS:CX,CY[/PLAYER], and each row also draws what the tile pass appends for its marked nodes
//                            (bit 7 of record B byte 1): 0x44d77e for each such node from the west, then 0x44fff3 after the
//                            settler records of the row, as 0x44d3ae does. Each such record takes the slot of the settler that
//                            waits off that node (states 0x42 to 0x45), and the line gives w<slot>= the node's flag byte (byte 0 of
//                            record A). With /PLAYER the player bits of the mark are set too.
//
// The graphics archive is read from the install (loca/SPAD.PA) into the emulator and the rule data of its entry 2 is
// prepared as RuleData_Load (0x41e8e0) does, because that routine reaches the archive through the register block at its
// program address, which the harness does not use.
//@category OpenSettlers

import java.io.File;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.List;

public class EmulateDraw extends EmulateMapStart {

    private static final long GAME_VIEW = PLAYERS + 0x9000L;
    private static final long OTHER_VIEW = PLAYERS + 0x9400L;
    private static final long ROW_LISTS = 0x26000000L;
    private static final long ARCHIVE = 0x30000000L;
    private static final long ARCHIVE_BASE = 0x6812ecL;
    private static final long PROGRAM_REGISTERS = 0x674000L;

    private static final long VIEW_PASS = 0x42f4f1L;
    private static final long ROW_DRAW = 0x44ffe7L;
    private static final long DRAW_SETTLER = 0x406610L;
    private static final long BLIT = 0x405590L;
    private static final long BLIT_COLOUR = 0x405880L;
    private static final long SHADOW = 0x4061a0L;
    private static final long SOUND = 0x44fe13L;
    // The waiting-carrier record of a marked tile (0x44d77e), and a scratch list for a row's records, which 0x44fff3 draws.
    private static final long WAITING_RECORD = 0x44d77eL;
    private static final long WAITING_DRAW = 0x44fff3L;
    private static final long WAITING_LIST = PLAYERS + 0x9800L;
    // The record builder 0x43f537, which 0x42f512 calls at 0x42f7a0: its settler is the item at +0x24 of the register block.
    private static final long RECORD_BUILDER = 0x43f537L;
    private static final long RECORD_BUILT = 0x42f7a5L;
    // A knight's figure handler (0x440611, reached for the figure bytes 0x80 to 0xbf) builds its opponent's record too: it calls the body of
    // the record builder (0x43f551, past the test of the node's settler word) for the opponent's item at 0x4408e8, which returns to 0x4408ed.
    // The opponent's record is appended before the knight's own.
    private static final long OPPONENT_BUILDER = 0x43f551L;
    private static final long OPPONENT_BUILT = 0x4408edL;
    private static final long[] STOPS = {
        RETURN, DRAW_SETTLER, BLIT, BLIT_COLOUR, SHADOW, SOUND, RECORD_BUILDER, RECORD_BUILT, OPPONENT_BUILDER,
        OPPONENT_BUILT
    };

    // The building draw of a tile (0x44e329, which 0x44d5b4 calls for the object codes 2 and 3) and the routines it reaches that draw:
    // the shadows (0x4061a0 through 0x44da4d, 0x406210 through 0x44fee2), the sprite (0x4062e0), the grown sprite (0x406350), and the
    // sprite of a good (0x44de9a); and the sound requests (0x44fe13, 0x44fd5f).
    private static final long BUILDING_DRAW = 0x44e329L;
    private static final long SPRITE = 0x4062e0L;
    private static final long GROWN_SHADOW = 0x406210L;
    private static final long GROWN = 0x406350L;
    private static final long GOOD_SPRITE = 0x44de9aL;
    private static final long SOUND_REQUEST = 0x44fd5fL;
    private static final long[] SITE_STOPS = {
        RETURN, SHADOW, SPRITE, GROWN_SHADOW, GROWN, GOOD_SPRITE, SOUND, SOUND_REQUEST, BLIT, BLIT_COLOUR
    };

    // site@X,Y in place of the camera: the building of the node X,Y is drawn alone (0x44e329) instead of the settler draw path.
    private boolean siteMode;
    // waiting@CX,CY: the tile pass's waiting records are drawn too.
    private boolean waitingMode;
    private final List<String> waitingNodes = new ArrayList<>();
    private int siteX;
    private int siteY;

    // CX,CY/PLAYER: before each view pass of a window the player bits of every settler item (bits 0 and 1 of byte 0) are set to PLAYER, so the
    // draw path reads a settler of that player. The verbs' game has no settler of another player than 0. 0 leaves the bits as the game wrote them.
    private int asPlayer;

    // The 640 by 480 view (0x4200b6): 38 columns, 28 rows, the scan starts 0x10 columns and 0x0e rows before the node.
    private static final int VIEW_COLUMNS = 0x26;
    private static final int VIEW_ROWS = 0x1c;
    private static final int ROW_LIST_BYTES = 0x1fa;
    private static final int SETTLER_BYTES = 16 * 64;

    private final List<String> lines = new ArrayList<>();
    private final List<String> noise = new ArrayList<>();
    private int[][] windows;
    private int cameraX;
    private int cameraY;
    private byte[] archive;
    private boolean viewReady;
    private int recorded;
    private byte[] settlersSeen = new byte[SETTLER_BYTES];

    // The settler of each record a row's list holds, in the order of the list (found when 0x43f537 appends a record: the
    // row whose list pointer moved), and the records drawn: the settler's slot and the sprites of the draw being run.
    private final List<List<Integer>> rowSettlers = new ArrayList<>();
    private int builderSlot;
    private int opponentSlot = -1;
    private byte[] listPointers;
    private int row;
    private int rowIndex;
    private int slot;
    private final List<String> drawn = new ArrayList<>();
    private final List<String> sprites = new ArrayList<>();
    private int blits;
    private int first;
    private int second;

    @Override
    public void println(String message) {
        if (message.startsWith("EMU draw ")) {
            super.println(message);
        } else {
            noise.add(message);
        }
    }

    @Override
    protected void draw(String rest) throws Exception {
        String[] parts = rest.split(":", 3);
        windows = windows(parts[0]);
        siteMode = parts[1].startsWith("site@");
        waitingMode = parts[1].startsWith("waiting@");
        String[] where = parts[1].substring(siteMode ? 5 : waitingMode ? 8 : 0).split("/");
        asPlayer = where.length > 1 ? Integer.parseInt(where[1]) : 0;
        if (asPlayer < 0 || asPlayer > 3) {
            throw new IllegalArgumentException("draw: /PLAYER is 0 to 3, not " + asPlayer);
        }
        if (siteMode && asPlayer != 0) {
            throw new IllegalArgumentException("draw: /PLAYER goes with the settler draw, not with site@");
        }
        String[] camera = where[0].split(",");
        cameraX = Integer.parseInt(camera[0]);
        cameraY = Integer.parseInt(camera[1]);
        siteX = cameraX;
        siteY = cameraY;
        String verb = parts[2].substring(0, parts[2].indexOf(':'));
        String args = parts[2].substring(parts[2].indexOf(':') + 1);
        archive = Files.readAllBytes(archiveFile().toPath());
        switch (verb) {
            case "carrier" -> carrier(args);
            case "wood" -> worker(args, true);
            case "goods" -> {
                reserveFlagZero = true;
                defaultPriorities = true;
                worker(args, true);
            }
            case "remove" -> {
                reserveFlagZero = true;
                defaultPriorities = true;
                reserveBuildingZero = true;
                remove(args);
            }
            case "construct" -> {
                reserveFlagZero = true;
                defaultPriorities = true;
                reserveBuildingZero = true;
                phaseRoutine = true;
                remove(args);
            }
            case "home" -> {
                reserveBuildingZero = true;
                home(args);
            }
            case "fight" -> {
                reserveFlagZero = true;
                defaultPriorities = true;
                reserveBuildingZero = true;
                fight(args);
            }
            case "attack" -> {
                reserveFlagZero = true;
                defaultPriorities = true;
                reserveBuildingZero = true;
                attack(args);
            }
            default -> throw new IllegalArgumentException(
                    "draw: runs carrier, wood, goods, remove, construct, home, fight, or attack, not " + verb);
        }
        for (String line : noise) {
            if (line.contains("REFUSED")) {
                throw new IllegalStateException("the game did not start as asked: " + line);
            }
        }
        if (recorded == 0) {
            throw new IllegalStateException("no pass of the windows was reached: the run never reached the draw path");
        }
        super.println("EMU draw view cam=" + cameraX + "," + cameraY + " passes=" + recorded);
        for (String line : lines) {
            super.println(line);
        }
        super.println("EMU draw end passes=" + recorded);
    }

    private static int[][] windows(String list) {
        String[] parts = list.split(",");
        int[][] result = new int[parts.length][];
        for (int i = 0; i < parts.length; i++) {
            String[] ends = parts[i].split("-");
            result[i] = new int[] {Integer.parseInt(ends[0]), Integer.parseInt(ends[1])};
        }
        return result;
    }

    private File archiveFile() {
        String game = System.getenv("EMU_GAME");
        if (game == null) {
            throw new IllegalStateException("EMU_GAME names no install: run through emulate.py");
        }
        File loca = child(new File(game), "loca");
        return child(loca, "spad.pa");
    }

    private static File child(File folder, String name) {
        File[] files = folder.listFiles();
        if (files != null) {
            for (File file : files) {
                if (file.getName().equalsIgnoreCase(name)) {
                    return file;
                }
            }
        }
        throw new IllegalStateException("no " + name + " in " + folder);
    }

    @Override
    protected void afterPass(int pass, int clock) throws Exception {
        boolean inside = false;
        int start = Integer.MAX_VALUE;
        for (int[] window : windows) {
            inside |= pass >= window[0] && pass <= window[1];
            start = Math.min(start, window[0]);
        }
        if (pass < start) {
            return;
        }
        if (!viewReady) {
            prepareView();
            viewReady = true;
        }
        if (siteMode) {
            if (inside) {
                drawSite(pass, clock);
            }
            return;
        }
        if (asPlayer != 0) {
            for (int slot = 0; slot < 64; slot++) {
                long item = TABLES + 0x40000 + 16L * slot;
                if (getInt(item + 4) == 0) {
                    // A free slot holds no node; the original cannot hold a player in it.
                    continue;
                }
                int byteZero = emu.readMemory(toAddr(item), 1)[0] & 0xff;
                emu.writeMemory(toAddr(item), new byte[] {(byte) ((byteZero & ~3) | asPlayer)});
            }
        }
        drawn.clear();
        waitingNodes.clear();
        byte[] before = emu.readMemory(toAddr(TABLES + 0x40000), SETTLER_BYTES);
        rowSettlers.clear();
        for (int i = 0; i <= VIEW_ROWS; i++) {
            rowSettlers.add(new ArrayList<>());
        }
        runWithHooks(VIEW_PASS);
        putInt(REGISTERS + 0x20, GAME_VIEW);
        putInt(REGISTERS + 0x2c, getInt(GAME_VIEW + 0x92));
        for (row = 0; row <= VIEW_ROWS; row++) {
            rowIndex = 0;
            runWithHooks(ROW_DRAW);
            endRecord();
            if (waitingMode) {
                drawWaiting(row);
            }
        }
        if (!inside) {
            return;
        }
        if (drawn.isEmpty()) {
            throw new IllegalStateException("pass " + pass + " draws no settler");
        }
        StringBuilder line = new StringBuilder("EMU draw pass=" + pass + " clock=" + clock);
        byte[] now = emu.readMemory(toAddr(TABLES + 0x40000), SETTLER_BYTES);
        for (int slot = 0; slot < 64; slot++) {
            boolean changed = false;
            for (int i = 0; i < 16; i++) {
                changed |= now[16 * slot + i] != settlersSeen[16 * slot + i];
            }
            if (changed) {
                // The 16 bytes, then the height byte of the node the settler stands on (the map's byte 1, 0x43f537).
                long node = getInt(TABLES + 0x40000 + 16L * slot + 4);
                line.append(" s").append(slot).append("=").append(hex(TABLES + 0x40000 + 16L * slot, 16)).append("/")
                        .append(hex(getInt(STATE + 0x24) + node + 1, 1));
            }
        }
        settlersSeen = now.clone();
        // The timer and the stamp (the words at 2 and 8) each drawn settler held before the view pass gave it a turn.
        for (String record : drawn) {
            int drawnSlot = Integer.parseInt(record.substring(0, record.indexOf(':')));
            StringBuilder held = new StringBuilder();
            for (int i : new int[] {2, 3, 8, 9}) {
                held.append(String.format("%02X", before[16 * drawnSlot + i] & 0xff));
            }
            line.append(" t").append(drawnSlot).append("=").append(held);
        }
        for (String node : waitingNodes) {
            line.append(" w").append(node);
        }
        line.append(" d=").append(String.join("|", drawn));
        lines.add(line.toString());
        recorded++;
    }

    /**
     * Draws the waiting records of the view row viewRow as the tile pass and the row draw do (0x44d5b4, 0x44d3ae): 0x44d77e for
     * each node of the map row whose mark byte has bit 7, from the west, into one list, which 0x44fff3 then draws.
     */
    private void drawWaiting(int viewRow) throws Exception {
        long layerA = getInt(STATE + 0x24);
        int bits = getWord(STATE + 0x30);
        int width = 1 << (bits - 1);
        int y = (cameraY - 0x0e + viewRow) & getWord(STATE + 0x34);
        List<Integer> settlers = rowSettlers.get(viewRow);
        // The row draw walks the row lists through this block (+0x2c), so it is put back afterwards.
        byte[] registers = emu.readMemory(toAddr(REGISTERS), 0x40);
        long at = WAITING_LIST;
        rowIndex = settlers.size();
        for (int x = 0; x < width; x++) {
            long record = layerA + (((long) y << bits) + x) * 4;
            int mark = emu.readMemory(toAddr(record + getWord(STATE + 0x36) + 1), 1)[0] & 0xff;
            if ((mark & 0x80) == 0) {
                continue;
            }

            int waiting = waitingSettler(record - layerA);
            settlers.add(waiting);
            int flags = emu.readMemory(toAddr(record), 1)[0] & 0xff;
            waitingNodes.add(waiting + "=" + String.format("%02X", flags));
            putInt(REGISTERS + 0x34, STATE);
            putInt(REGISTERS + 0x30, record);
            putInt(REGISTERS + 0x2c, at);
            putWord(REGISTERS + 8, asPlayer != 0 ? (mark & ~3) | asPlayer : mark);
            putWord(REGISTERS + 0x10, 20 * y);
            putWord(REGISTERS + 0x18, 4 * x - 2 * y);
            runWithHooks(WAITING_RECORD);
            at = getInt(REGISTERS + 0x2c);
        }

        if (at != WAITING_LIST) {
            putWord(at, 0xffff);
            putInt(REGISTERS + 0x24, WAITING_LIST);
            runWithHooks(WAITING_DRAW);
            endRecord();
        }

        emu.writeMemory(toAddr(REGISTERS), registers);
    }

    /** The slot of the settler that waits off the node at the offset (states 0x42 to 0x45). */
    private int waitingSettler(long node) throws Exception {
        for (int slot = 0; slot < 64; slot++) {
            long item = TABLES + 0x40000 + 16L * slot;
            int state = emu.readMemory(toAddr(item + 10), 1)[0] & 0xff;
            if (getInt(item + 4) == node && state >= 0x42 && state <= 0x45) {
                return slot;
            }
        }

        throw new IllegalStateException("the marked node " + node + " has no waiting settler");
    }

    /**
     * Draws the building of the node siteX,siteY as the row draw 0x44d5b4 does for a tile whose object code is 2 or 3: 0x44e329 with
     * the tile's record (EDI +0x30) and its position, the column in units of 8 pixels (EDI +0, 32 * x - 16 * y over 8) and the row less
     * four times the height (EDI +4). A line lists the building's 18 bytes and what the draw drew (d=): for each call, in order,
     * sh<entry> for a shadow, <entry>/-1/x,y for a sprite drawn whole, <entry>/<fraction>/x,y for a sprite grown by the fraction (EDI
     * +0xc), and good<entry> for the sprite of a good, with the entry the call reads (EDI +8). On a finished boat builder the good is the
     * growing boat, listed as good<entry>/x,y.
     */
    private void drawSite(int pass, int clock) throws Exception {
        long layerA = getInt(STATE + 0x24);
        int bits = getWord(STATE + 0x30);
        long record = layerA + (((long) siteY << bits) + siteX) * 4;
        int slot = getWord(record + getWord(STATE + 0x36));
        long item = getInt(STATE + 0x9c) + 0x12L * slot;
        int height = emu.readMemory(toAddr(record + 1), 1)[0] & 0x1f;
        putInt(REGISTERS + 0x20, GAME_VIEW);
        putInt(REGISTERS + 0x30, record);
        putWord(REGISTERS, 4 * siteX - 2 * siteY);
        putWord(REGISTERS + 4, 20 * siteY - 4 * height);
        List<String> calls = new ArrayList<>();
        // Byte 4 of the item: the type in bits 2 to 6, bit 7 while the building is under construction.
        boolean finishedBoatBuilder = (emu.readMemory(toAddr(item + 4), 1)[0] & 0xfc) == 3 << 2;
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        emu.writeRegister(emu.getPCRegister(), BUILDING_DRAW);
        for (long stop : SITE_STOPS) {
            emu.setBreakpoint(toAddr(stop));
        }
        try {
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                int entry = (short) getWord(REGISTERS + 8);
                String at = (short) getWord(REGISTERS) + "," + (short) getWord(REGISTERS + 4);
                if (pc == RETURN) {
                    break;
                } else if (pc == SHADOW || pc == GROWN_SHADOW) {
                    calls.add("sh" + entry);
                } else if (pc == SPRITE) {
                    calls.add(entry + "/-1/" + at);
                } else if (pc == GROWN) {
                    calls.add(entry + "/" + getWord(REGISTERS + 0xc) + "/" + at);
                } else if (pc == GOOD_SPRITE) {
                    // A finished boat builder's one good sprite is its growing boat, listed with its place; a site's piles are not.
                    calls.add("good" + entry + (finishedBoatBuilder ? "/" + at : ""));
                } else if (pc != SOUND && pc != SOUND_REQUEST) {
                    throw new IllegalStateException("the building draw reached " + Long.toHexString(pc));
                }
                ret();
            }
        } finally {
            for (long stop : SITE_STOPS) {
                emu.clearBreakpoint(toAddr(stop));
            }
        }
        emu.writeRegister("ESP", esp + 4);
        if (calls.isEmpty()) {
            throw new IllegalStateException("pass " + pass + " draws nothing at the site");
        }
        lines.add("EMU draw pass=" + pass + " clock=" + clock + " b=" + hex(item, 0x12) + " d=" + String.join(";", calls));
        recorded++;
    }

    /** Builds the view and loads the archive: the state the draw path reads and the main loop has built by then. */
    private void prepareView() throws Exception {
        byte[] bytes = archive.clone();
        int offset = le(bytes, 8 * 2 + 4);
        // RuleData_Load: skip 4 bytes, then 200 dwords stored big-endian become little-endian in place.
        for (int i = 0; i < 200; i++) {
            int at = offset + 4 + 4 * i;
            byte a = bytes[at];
            byte b = bytes[at + 1];
            bytes[at] = bytes[at + 3];
            bytes[at + 1] = bytes[at + 2];
            bytes[at + 2] = b;
            bytes[at + 3] = a;
        }
        emu.writeMemory(toAddr(ARCHIVE), bytes);
        putInt(ARCHIVE_BASE, ARCHIVE);
        putInt(STATE + 0xb0, ARCHIVE + offset + 4);
        zero(ROW_LISTS, 0x74 + (VIEW_ROWS + 1) * ROW_LIST_BYTES + 0x100);
        zero(GAME_VIEW, 0x400);
        zero(GAME_VIEW + 0x400, 0x400);
        putWord(GAME_VIEW + 0x20, VIEW_COLUMNS);
        putWord(GAME_VIEW + 0x50, VIEW_ROWS);
        putWord(GAME_VIEW + 0x4a, 0x10);
        putWord(GAME_VIEW + 0x4c, 0x0e);
        putWord(GAME_VIEW + 0x46, cameraX);
        putWord(GAME_VIEW + 0x48, cameraY);
        putWord(GAME_VIEW + 0x9a, 32 * cameraX - 16 * cameraY);
        putWord(GAME_VIEW + 0x90, 20 * cameraY);
        putInt(GAME_VIEW + 0x92, ROW_LISTS);
        putInt(GAME_VIEW + 0x1a, GAME_VIEW + 0x200);
        emu.writeMemory(toAddr(OTHER_VIEW), new byte[] {1});
    }

    private static int le(byte[] bytes, int at) {
        return (bytes[at] & 0xff) | ((bytes[at + 1] & 0xff) << 8) | ((bytes[at + 2] & 0xff) << 16)
                | ((bytes[at + 3] & 0xff) << 24);
    }

    /** Runs the routine at entry to its return with the draw hooks set. */
    private void runWithHooks(long entry) throws Exception {
        long esp = emu.readRegister("ESP").longValue() - 4;
        emu.writeRegister("ESP", esp);
        putInt(esp, RETURN);
        emu.writeRegister(emu.getPCRegister(), entry);
        for (long stop : STOPS) {
            emu.setBreakpoint(toAddr(stop));
        }
        try {
            while (true) {
                emu.run(monitor);
                if (emu.getLastError() != null) {
                    throw new IllegalStateException("emulation failed: " + emu.getLastError());
                }
                long pc = emu.readRegister(emu.getPCRegister()).longValue();
                if (pc == RETURN) {
                    break;
                } else if (pc == DRAW_SETTLER) {
                    beginDraw();
                    emu.step(monitor);
                } else if (pc == BLIT || pc == BLIT_COLOUR) {
                    blit(pc == BLIT_COLOUR);
                    ret();
                } else if (pc == SHADOW || pc == SOUND) {
                    ret();
                } else if (pc == RECORD_BUILDER) {
                    builderSlot = (int) ((getInt(REGISTERS + 0x24) - (TABLES + 0x40000)) / 16);
                    listPointers = emu.readMemory(toAddr(ROW_LISTS), 4 * (VIEW_ROWS + 1));
                    emu.step(monitor);
                } else if (pc == RECORD_BUILT) {
                    attribute(builderSlot);
                    emu.step(monitor);
                } else if (pc == OPPONENT_BUILDER) {
                    opponentSlot = (int) ((getInt(REGISTERS + 0x24) - (TABLES + 0x40000)) / 16);
                    listPointers = emu.readMemory(toAddr(ROW_LISTS), 4 * (VIEW_ROWS + 1));
                    emu.step(monitor);
                } else if (pc == OPPONENT_BUILT) {
                    // Also reached by the jump past the call, where the knight has no opponent to draw.
                    if (opponentSlot >= 0) {
                        attribute(opponentSlot);
                        opponentSlot = -1;
                    }
                    emu.step(monitor);
                } else {
                    throw new IllegalStateException("stopped at " + Long.toHexString(pc));
                }
            }
        } finally {
            for (long stop : STOPS) {
                emu.clearBreakpoint(toAddr(stop));
            }
        }
        emu.writeRegister("ESP", esp + 4);
    }

    /** Gives the settler the record a build appended: each row list whose pointer moved since listPointers holds it, in the order of the appends. */
    private void attribute(int settler) throws Exception {
        byte[] after = emu.readMemory(toAddr(ROW_LISTS), 4 * (VIEW_ROWS + 1));
        for (int i = 0; i <= VIEW_ROWS; i++) {
            for (int k = 0; k < 4; k++) {
                if (after[4 * i + k] != listPointers[4 * i + k]) {
                    rowSettlers.get(i).add(settler);
                    break;
                }
            }
        }
        listPointers = after;
    }

    /** Returns from the routine the program counter stands at the entry of, as its ret does. */
    private void ret() throws Exception {
        long esp = emu.readRegister("ESP").longValue();
        emu.writeRegister(emu.getPCRegister(), getInt(esp));
        emu.writeRegister("ESP", esp + 4);
    }

    /**
     * The entry of 0x406610: the routine reads the register block at its program address, as the program's EDI points
     * there, so the block is copied there; the figure and second figure words are read for the entry numbers.
     */
    private void beginDraw() throws Exception {
        endRecord();
        emu.writeMemory(toAddr(PROGRAM_REGISTERS), emu.readMemory(toAddr(REGISTERS), 0x40));
        first = (short) getWord(REGISTERS + 0x10);
        second = (short) getWord(REGISTERS + 0xc);
        blits = 0;
        List<Integer> settlers = rowSettlers.get(row);
        if (rowIndex >= settlers.size()) {
            throw new IllegalStateException("row " + row + " draws a record no settler built");
        }
        slot = settlers.get(rowIndex++);
    }

    /** Closes the record being drawn: the settler's slot and its sprites. */
    private void endRecord() {
        if (!sprites.isEmpty()) {
            drawn.add(slot + ":" + String.join(";", sprites));
            sprites.clear();
        }
    }

    /** A blit call of 0x406610: the sprite pointer in EDX, then x and y (and the colour) on the stack. */
    private void blit(boolean colour) throws Exception {
        long esp = emu.readRegister("ESP").longValue();
        long edx = emu.readRegister("EDX").longValue() & 0xffffffffL;
        int x = (short) getInt(esp + 4);
        int y = (short) getInt(esp + 8);
        int entry = blits == 0 ? 1850 + first : blits == 1 ? 2500 + first : 3150 + second;
        int offset = le(archive, 8 * entry + 4);
        long expected = offset == 0 ? 0 : ARCHIVE + offset;
        if (edx != expected || colour != (blits == 1) || blits > 2) {
            throw new IllegalStateException("blit " + blits + " of the draw is not the entry " + entry);
        }
        sprites.add(entry + "/" + (colour ? (int) (getInt(esp + 12) & 0xffff) : -1) + "/" + x + "," + y);
        blits++;
    }
}
