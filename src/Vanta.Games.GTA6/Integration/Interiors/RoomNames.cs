using System;

namespace Vanta.Games.GTA6.Integration.Interiors;

/// <summary>
/// Names of rooms and entity sets of interiors, which the game stores only as hashes. Found by hashing combinations of
/// the words for parts of a building; each one is the hash of a room or a set of the game. Lower case.
/// Of the millions of combinations tried, about four could match by chance; matches that made no sense were left out.
/// </summary>
internal static class RoomNames
{
    public static string[] All => (Rooms + " " + Sets).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

    const string Rooms = """
        amu_1 armory atrium back_corridor backarea_storage backdoor backstage_1 bank_meeting_1 bank_office_1 basement bath bathroom bathroom_1
        bathroom_2 bed_1 bed_2 bed_3 bedroom bedroom1 bedroom2 bedroom_1 bedroom_2 bedroom_3 big_vault boathouse boiler_room br_1 bth_1 bth_2 bunker
        bur_1 cafe cctv_1 cd cd2 cd_01 cd_02 cd_1 cd_2 cd_3 cd_4 cd_5 cd_6 changing1 changing2 changing_1 changing_2 closet club_entrance
        club_office_1 club_vip_1 cnv_1 cor_1 cor_2 cor_3 cor_4 cor_gf_1 cor_gf_2 corridor corridor1 corridor2 corridor_01 corridor_02 corridor_1
        corridor_2 corridor_3 corridor_4 corridor_5 corridor_6 corridor_7 corridor_8 corridor_a corridor_b corridor_back corridor_east corridor_gf
        corridor_gf_2 corridor_gf_3 corridor_roof corridor_rt_1 corridor_south corridor_west dancefloor decont deli delivery_corridor depot diningroom
        dressing_1 dressing_room e1 e2 e3 east_stairwell elevator elevator1 elevator2 elevator_1 elevator_2 elevator_access_1 elevator_corridor
        elevator_foyer elevator_lobby elevator_shaft elevator_shaft_2 ent entrance entrance_01 exit_corridor f1 f1_2 f1_3 f2 f3 f4 f5 ff_ent floor1
        floor2 floor3 floor_3 flr_1 fo_1 fo_2 foyer foyer_01 foyer_1 foyer_2 foyer_3 freezer front_store frontroom garage_1 garage_entrance gf gf_1
        gf_2 gf_3 gf_cd gf_cd_1 gf_of gf_sr gf_sr_2 gf_to gf_toilet_1 grg_01 grg_1 ground_floor ground_floor_2 gs_01 gs_1 gs_cd gs_of gs_sr gs_sr_2
        gs_to gym_corridor hairdresser hall hall_1 hall_2 hallway hangar_01 hanger_01 keypad kitch_1 kitchen kitchen_01 kitchen_living kliv_1 klv_1
        kt_1 ktn_1 la_1 lau_1 laundry laundry_1 laundry_room liv_1 living livingroom lobby lockup lockup1 lok1 lok_1 main_corridor main_entrance
        main_fo main_kitchen main_room main_room_01 main_sr mainroom mall meeting_room motel of of_01 of_02 of_03 of_04 of_06 of_1 of_2 of_3 of_5 of_6
        of_7 off_1 off_2 off_3 off_4 office1 office2 office_01 office_02 office_03 office_1 office_2 office_3 office_gf office_gf2 office_small_3
        parlour_1 ra_1 ra_2 ra_3 ra_4 ra_5 ra_6 ra_7 ra_8 ra_9 reception refrigeration ret_1 retail retail1 retail_01 retail_02 retail_03 retail_1
        retail_front retail_store roof roof_access roof_access_1 roofaccess room1 room2 room3 room4 room5 room_01 room_abandoned room_access
        room_apt_1 room_apt_2 room_apt_3 room_apt_4 room_apt_6 room_apt_7 room_apt_8 room_apt_9 room_apt_lobby room_armory room_armory2
        room_arrivals_1 room_arrivals_2 room_atrium room_backarea room_backoffice room_backroom room_backroom_01 room_backstage room_backstage_1
        room_backstage_cd room_backstage_to room_bank room_bank_1 room_bar room_bar_1 room_bar_entrance room_bar_toilet room_barn room_basement
        room_basement_entrance room_basement_lounge room_bath room_bath2 room_bathroom room_bathroom_1 room_bathroom_2 room_bed room_bed1 room_bed2
        room_bed_1 room_beda room_bedb room_bedroom room_bedroom_1 room_bedroom_2 room_bedroom_3 room_biggym room_biggym_stairs room_break_room
        room_breakroom room_bridge_control room_briefing room_bunker room_bunker_entrance room_bunker_entrance_2 room_bunker_room_1 room_bunker_room_3
        room_bunker_tunnel room_bunker_tunnel_3 room_cabin_1 room_cabin_2 room_cabin_3 room_cafe room_cafe_1 room_canteen room_canteen_room
        room_captain room_cd_1 room_change room_change_1 room_change_cd room_changing room_chopshop room_clinic_shell room_coffeedeli room_coldroom
        room_commonarea room_concourse_1 room_concourse_2 room_concoursegf_1 room_concoursegf_2 room_concoursegf_bridge room_conference
        room_conference_gf_1 room_conference_gf_2 room_connector room_connector_1 room_control room_control_room room_controlff room_controlgf
        room_corridor room_corridor1 room_corridor2 room_corridor_01 room_corridor_02 room_corridor_03 room_corridor_04 room_corridor_05
        room_corridor_06 room_corridor_1 room_corridor_2 room_corridor_3 room_corridor_elevator room_corridor_left room_corridor_right
        room_corridor_shell room_dancefloor_lower room_dancefloor_upper room_deck room_deli room_delivery room_detective room_dining room_doctorslab
        room_doctorsoffice room_dressing_room room_dyno room_elevator room_elevator_03 room_elevator_05 room_elevator_1 room_elevator_2
        room_elevator_level room_elevator_lobby_1 room_elevator_shaft room_elevator_shaft_01 room_elevator_shaft_02 room_elevator_shaft_1
        room_elevator_shaft_2 room_elevator_shaft_3 room_ensuite_a room_entertainment room_entrance room_entrance_1 room_entrance_corridor
        room_entrance_ent room_entrance_lower room_entrance_rooftop room_entryway room_escalator_1 room_escalator_2 room_escalator_3 room_escalator_4
        room_escalator_5 room_ev_1 room_evidence room_evidlobby room_exitcorridor room_fence_1 room_ff room_floor_1 room_floor_2 room_floor_3
        room_floor_4 room_floor_5 room_foyer room_foyer_1 room_foyer_2 room_foyer_3 room_foyer_gf room_foyer_pool room_foyer_shell room_front
        room_front_entrance room_frontoffice room_fs_1 room_games room_garage room_garage_shell room_gatordeli room_gf room_gf_1 room_gf_2
        room_gf_corridor room_gf_hall room_gf_kitchen room_gf_lounge room_gf_office room_gf_teller room_gf_toilet room_gf_vault room_green_room
        room_guest_bathroom room_guest_bedroom room_gym room_gym_changing room_gym_changing_f room_gym_elevator room_gym_entrance room_gym_lobby
        room_gym_main room_gym_spa room_gym_toilet_1 room_gym_toilet_2 room_hall room_hall_1 room_hallway_1 room_hallway_6 room_hallway_7 room_hangar
        room_hanger room_hangout room_holding room_holding2 room_hotel_room room_hotellobby room_house room_kitchen room_kitchen_01
        room_kitchen_storage room_klv room_lab room_laundry room_laundry_room room_lineup room_living room_living_room room_livingarea room_livingroom
        room_livingroom_1 room_livingroom_2 room_loading_bay room_lobby room_lobby1 room_lobby2 room_lobby_01 room_lobby_02 room_lobby_1 room_lobby_2
        room_lobby_dining room_lobby_gf_1 room_lobby_hall room_lobbyreception room_lobbysecurity room_locker room_locker_room room_lockerroom
        room_lockup room_lok room_lostnfound_1 room_lounge room_lounge_b room_lower_lobby room_main room_main_bar room_main_entrance room_main_foyer
        room_main_foyer_1 room_main_garage room_main_hall room_main_lobby room_main_room_01 room_mainfloor room_mainfloor_gf room_mainroom
        room_manager_office room_mansion room_master_bedroom room_masterbedliving room_masterbedroom room_masterbedroom_1 room_masterbedroom_2
        room_meeting_room room_meeting_room_01 room_meeting_room_02 room_meeting_room_03 room_meeting_room_04 room_meth_lab room_mezzanine
        room_mezzanine_office room_mezzanine_office_2 room_mod_1 room_mod_3 room_mod_room_1 room_mod_room_2 room_mod_shop room_modshop room_motel
        room_motel_foyer_1 room_motelroom room_observ room_of_1 room_office room_office2 room_office_01 room_office_02 room_office_1 room_office_2
        room_office_corridor room_office_lobby room_office_small_01 room_office_small_02 room_office_small_03 room_office_small_04 room_overbridge
        room_pantry room_pharmacy room_planning room_pool room_pool_lobby room_pool_lobby_1 room_pool_room room_prelobby_1 room_prelobby_2
        room_private room_private_corridor room_private_corridor_1 room_private_room room_private_room_1 room_private_room_2 room_private_room_3
        room_rear_entrance room_recep room_reception room_reception_01 room_recording_corridor room_records room_recroom room_retail room_roof_access
        room_roof_access_1 room_room room_room1 room_room_1 room_room_2 room_room_3 room_room_4 room_room_corridor room_room_corridor_1
        room_room_corridor_2 room_room_corridor_3 room_room_corridor_4 room_room_entrance_4 room_room_foyer_1 room_room_garage room_room_kitchen
        room_room_lobby room_room_lobby_1 room_room_lobby_2 room_room_lobby_3 room_room_lobby_4 room_room_lobby_5 room_room_main room_room_main_02
        room_room_mod_shop room_room_office room_room_office_01 room_room_shell room_room_stairs_01 room_room_storage room_room_store room_room_studio
        room_room_toilet room_room_utility room_roomshell_03 room_roomshell_04 room_roomshell_2 room_roomshell_3 room_sandwichshop room_sauna
        room_sauna_corridor room_sauna_toilet room_secevidence room_security room_security_1 room_security_office_1 room_sergeant room_server
        room_service_corridor_1 room_service_corridor_2 room_service_corridor_3 room_service_corridor_4 room_service_room room_service_room_2
        room_service_room_3 room_service_room_4 room_service_stair room_shack room_shaft room_shaft_01 room_shed room_shell room_shop room_shower
        room_side room_side_bar room_side_entrance room_side_room room_side_room_1 room_sideb room_sideoffice room_sideroom room_sideroom_02
        room_sideroom_1 room_slobby room_small_foyer_1 room_small_foyer_2 room_st_1 room_staffroom room_stair room_stair_access room_staircase
        room_stairs room_stairs_03 room_stairs_05 room_stairs_08 room_stairs_1 room_stairs_2 room_stairway room_stairwell room_stairwell_1
        room_stairwell_2 room_station room_steam room_storage room_storage_room room_store room_store_1 room_store_2 room_store_3 room_store_4
        room_storefront room_storeroom room_storeroom_2 room_studio_1 room_studio_2 room_studio_3 room_studio_storage room_tanning room_tanning1
        room_tanning2 room_ticket_office room_tickets room_to room_to_1 room_toilet room_toilet_1 room_toilet_2 room_toilet_a room_toilet_b
        room_toilet_rooftop room_toiletgf_1 room_toiletgf_2 room_trailer room_tunnel room_tunnel_01 room_tunnel_02 room_tv room_upper_1
        room_utility_room room_utility_room_1 room_vault room_vip_bar room_vip_lounge room_visitation room_waiting room_walkway_1 room_walkway_4
        room_walkway_5 room_warehouse room_warehouse_1 room_warehouse_shell room_westrooms room_workshop room_workshop_01 room_workshop_02 rt rt1
        rt_01 rt_1 rt_2 rt_cd_1 rt_ent rt_ent_1 s1 safe_room salon_1 security_room server_room service_1 service_2 service_cor_1 service_corridor
        service_office service_room service_room1 service_room2 shaft shaft_01 shaft_1 shaft_2 shop1 shop_abandoned shop_floor shopfloor shopfront_1
        showroom side_entrance small_corridor small_office small_office_1 small_office_2 sr sr1 sr_01 sr_02 sr_03 sr_1 sr_2 srv_1 srv_corridor_1 st_01
        st_1 st_2 staff_1 staff_kitchen staff_wc stair stair_1 stair_access staircase_1 staircase_2 stairs_1 stairs_2 stairwell stairwell_1
        stairwell_2 stairwell_corridor stairwell_west storage_01 storage_02 storage_03 storage_1 storage_2 storage_a storage_b storage_corridor
        storage_room_1 store store_1 store_front store_room store_room1 store_room_01 store_room_02 store_room_1 storefront storeroom storeroom_1 str2
        str_1 str_room str_room_2 sun_1 sun_room sv sv_01 sv_02 sv_1 sv_2 sv_3 sv_4 sv_corridor sv_corridor_1 sv_corridor_2 sv_room sv_room_1
        sv_room_2 sv_room_3 sv_room_4 teller terminal to to_01 to_02 to_1 to_2 to_4 toil_1 toilet toilet1 toilet_01 toilet_1 toilet_2 toilet_gf
        toilet_gf1 toilet_gf2 trailer trailer_bath trailer_bed upstairs_corridor ut ut_01 ut_02 ut_1 ut_2 util_1 util_2 utility1 utility2 utility_01
        utility_02 utility_03 utility_04 utility_1 utility_1_b utility_2 utility_3 utility_4 utility_gf utility_room utility_rt_1 vault_01 vault_1
        vault_lobby vault_small warehouse1 warehouse2 warehouse3 warehouse_01 warehouse_02 warehouse_03 warehouse_1 warehouse_2 warehouse_3
        warehouse_4 warehouse_cabin wc wh1 wh2 wh_01 wh_02 wh_03 wh_04 wh_1 whs whs1 whs_1 whs_2 whs_3 whs_4 workshop
        """;

    const string Sets = """
        armory_damaged armory_default artwork cabinet cafeteria cars curtain_1 curtain_2 curtain_3 default_bed default_bed_2 default_curtains
        dj_curtains door_doorframe doors_tint dressing_2 empty_1 empty_2 empty_3 garage_default garage_fire generic_dressing lighting_bespoke
        lighting_car lighting_shed massage messy_bed pickup_health prop_generic prop_plant prop_table prop_tint prop_tint_01 prop_tint_02 prop_tint_04
        prop_tint_05 prop_tint_06 prop_tint_07 rug_tint set_1 set_2 set_3 set_4 set_5 set_6 set_aftermath set_blinds set_burnt set_burnt_02 set_cash_1
        set_clutter set_cocaine_1 set_commodities_1 set_default set_default_stage set_drugs set_drugs_02 set_drugs_03 set_easel set_intact
        set_jewelry_pickup set_mouse set_mouse_01 set_mouse_02 set_mouse_03 set_mouse_04 set_pickup set_radio set_rubble set_stairs_cover
        set_style_drugs set_style_drugs_02 shelves_tint shopfront_default stairs_barrier table_set table_tint tables_cover tables_tint temp_assets
        temp_assets_backup vip_table
        """;
}
