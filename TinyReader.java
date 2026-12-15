import org.h2.mvstore.MVStore;
import org.h2.mvstore.MVMap;
import com.fasterxml.jackson.databind.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class TinyReader {
  static final ObjectMapper JSON = new ObjectMapper();
  static Set<String> regularNumbers(JsonNode node, String group) {
    Set<String> result = new HashSet<>();
    for (JsonNode number : node.path("episodeNumbers")) {
      if (!group.equals(number.path("episodeGroup").path("episodeGroupType").asText())) continue;
      int season = number.path("season").asInt(0), episode = number.path("episode").asInt(0);
      if (season > 0 && episode > 0) result.add(season + "x" + episode);
    }
    return result;
  }
  static String encode(String value) { return Base64.getEncoder().encodeToString(value.getBytes(StandardCharsets.UTF_8)); }
  static String endYear(JsonNode show) {
    if (!"ENDED".equals(show.path("status").asText())) return "";
    java.time.LocalDate last = null; int regular = 0;
    for (JsonNode episode : show.path("dummyEpisodes")) {
      if (regularNumbers(episode, "AIRED").isEmpty()) continue;
      regular++;
      try {
        java.time.LocalDate date = java.time.LocalDate.parse(episode.path("firstAired").asText());
        if (date.isAfter(java.time.LocalDate.now())) return "";
        if (last == null || date.isAfter(last)) last = date;
      } catch (java.time.DateTimeException ex) { return ""; }
    }
    int start = show.path("year").asInt(0);
    return regular > 0 && last != null && start > 0 && last.getYear() >= start ? Integer.toString(last.getYear()) : "";
  }
  static void row(String type, String id, String title, String year, String parent, int season, int episode, JsonNode node) {
    JsonNode main = null;
    for (JsonNode f : node.path("mediaFiles")) {
      if (!"VIDEO".equals(f.path("type").asText())) continue;
      if (main == null || f.path("filesize").asLong() > main.path("filesize").asLong()) main = f;
    }
    String resolution = "", codec = "", runtime = "";
    if (!"S".equals(type)) {
      long secs = main == null ? 0 : main.path("durationInSecs").asLong();
      if (secs <= 0) secs = node.path("runtime").asLong() * 60;
      if (secs > 0) { long mins = secs / 60; runtime = (mins / 60) + ":" + String.format(Locale.ROOT, "%02d", mins % 60); }
      if (main != null) {
        int w = main.path("videoWidth").asInt(), h = main.path("videoHeight").asInt();
        if (w > 0 && h > 0) {
          int tier = w >= 7000 || h >= 4000 ? 4320 : w >= 3600 || h >= 2000 ? 2160 : w >= 2500 || h >= 1300 ? 1440 : w >= 1800 || h >= 1000 ? 1080 : w >= 1200 || h >= 700 ? 720 : h >= 540 ? 576 : 480;
          resolution = tier + "p";
        }
        codec = main.path("videoCodec").asText().trim();
        if (codec.equalsIgnoreCase("h265") || codec.equalsIgnoreCase("hevc")) codec = "H.265";
        else if (codec.equalsIgnoreCase("h264") || codec.equalsIgnoreCase("avc")) codec = "H.264";
        else if (codec.equalsIgnoreCase("av1")) codec = "AV1";
      }
    }
    String imdb = node.path("ids").path("imdb").asText();
    if (!imdb.matches("tt[0-9]{7,10}")) imdb = "";
    long fileSize = main == null || "S".equals(type) ? 0 : Math.max(0, main.path("filesize").asLong());
    String mediaSource = "S".equals(type) ? "" : node.path("mediaSource").asText();
    // Folder of the movie, series or season (17th field); empty when tinyMM has none.
    String folder = node.path("path").asText("");
    System.out.println(type+"\t"+encode(id)+"\t"+encode(title)+"\t"+encode(year)+"\t"+encode(parent)+"\t"+season+"\t"+episode+"\t"+encode(resolution)+"\t"+encode(runtime)+"\t"+encode(codec)+"\t"+encode(imdb)+"\t"+fileSize+"\t"+encode(mediaSource)+"\t"+-1+"\t"+encode("")+"\t"+encode("S".equals(type)?endYear(node):"")+"\t"+encode(folder));
  }
  static void titles(String file, String mapName, String type) throws Exception {
    try (MVStore store = new MVStore.Builder().fileName(file).readOnly().open()) {
      MVMap<Object,Object> map = store.openMap(mapName);
      for (Map.Entry<Object,Object> entry : map.entrySet()) {
        JsonNode node = JSON.readTree((String)entry.getValue());
        row(type,entry.getKey().toString(),node.path("title").asText(),node.path("year").asText(),"",-1,-1,node);
      }
    }
  }
  public static void main(String[] args) throws Exception {

    titles(args[0],"movies","M");
    titles(args[1],"tvshows","S");
    try (MVStore store = new MVStore.Builder().fileName(args[1]).readOnly().open()) {
      MVMap<Object,Object> map = store.openMap("episodes");
      for (Map.Entry<Object,Object> entry : map.entrySet()) {
        JsonNode node = JSON.readTree((String)entry.getValue());
        JsonNode numbers = node.path("episodeNumbers");
        String group = "";
        for (JsonNode number : numbers) if ("AIRED".equals(number.path("episodeGroup").path("episodeGroupType").asText())) group = "AIRED";
        if (group.isEmpty() && numbers.isArray() && numbers.size()>0) group = numbers.get(0).path("episodeGroup").path("episodeGroupType").asText();
        boolean emitted = false;
        for (JsonNode number : numbers) {
          if (!group.equals(number.path("episodeGroup").path("episodeGroupType").asText())) continue;
          int season = number.path("season").asInt(0), episode = number.path("episode").asInt(-1);
          if (season < 0 || episode < 0) continue;
          row("E",entry.getKey().toString(),node.path("title").asText(),node.path("year").asText(),node.path("tvShowId").asText(),season,episode,node);
          emitted = true;
        }
        if (!emitted) row("E",entry.getKey().toString(),node.path("title").asText(),node.path("year").asText(),node.path("tvShowId").asText(),-1,-1,node);
      }
    }
  }
}
