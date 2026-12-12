# NS7 v1, tab separated. Extract only known game events. Never copy raw input, free text or paths.
# The QA namespace is deliberately incompatible with observation imports.
BEGIN {
    OFS = "\t"
    if (who !~ /^(P0[1-4]|QA)$/ || part !~ /^[AB]$/ || ticket !~ /^[AB]-[a-zA-Z0-9]+$/ || substr(ticket,1,1)!=part) {
        invalid = 1
        exit
    }
    seq["Level_01_Entry"]="1-01"
    seq["Level_C1M_02_ShedHall"]="1-02"
    seq["Level_02_Rotation"]="1-03"
    seq["Level_03_Connection"]="1-04"
    seq["Level_C7_Opera"]="6-01"
    seq["Level_ParadoxSanctuary"]="6-01b"
    print "NS7/1",who,part,ticket,"f148a337"
}
function value(key,    i,x) {
    for(i=3;i<=NF;i++) if(index($i,key "=")==1) {
        x=substr($i,length(key)+2)
        return (x ~ /^[a-zA-Z0-9_][a-zA-Z0-9_.-]*$/ && length(x)<=64) ? x : "-"
    }
    return "-"
}
function number(key,    i,x) {
    for(i=3;i<=NF;i++) if(index($i,key "=")==1) {
        x=substr($i,length(key)+2)
        return (x ~ /^-?[0-9]+([.][0-9]+)?$/ && length(x)<14) ? x : "-"
    }
    return "-"
}
function row(event,a,b,result,extra) {
    print int(clock),code,event,a,b,result,extra
    count++
}
/^\[(Autoplay|Tour|Passage|Opera take)\]/ { bot=1; next }
/^\[FrameTimes\] sec=[0-9]+ / { clock=substr($2,5)+1; next }
$1=="[Playtest]" || $1=="[Opening]" {
    code=seq[value("level")]
    if (code=="") next
    if (part=="A" ? code !~ /^1-/ : code !~ /^6-/) next
    kind=$2
    if ($1=="[Opening]") {
        if (kind ~ /^(first_stop|first_contact|first_rejection)$/)
            row(kind,value("room"),number("yaw"),number("t"),number("x") "," number("y") "," number("z"))
        next
    }
    if (kind=="level_start") {
        if (!began && (part=="A" ? code!="1-01" : code!="6-01")) invalid=1
        began=1
        row(kind,"-","-","-",value("comfort"))
    } else if (kind=="level_complete") row(kind,"-","-","ok",number("total"))
    else if (kind=="traverse" || kind=="connect") row(kind,value("source"),value("target"),value("result"),"-")
    else if (kind=="rotate") row(kind,value("room"),value("axis"),value("result"),number("turns"))
    else if (kind=="cue" && value("event")=="go" && value("lever")=="Go_Desk") row("go","-","-",value("result"),"-")
    else if (kind=="act") row(kind,value("from"),value("to"),"-",value("via"))
    else if (kind=="undo" || kind=="reset" || kind=="zone_reset") row(kind,"-","-","-","-")
}
END {
    if (invalid || !began || (bot && who!="QA")) exit 2
    print "END",count
}
