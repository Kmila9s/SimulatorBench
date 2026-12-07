-- Ejerce: FSM Mealy de 5 estados (tipo enumerado) que detecta la secuencia 10110 con traslape; estilo de dos procesos (registro + siguiente estado/salida).
library ieee;
use ieee.std_logic_1164.all;

entity fo_seq_detect is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    din   : in  std_logic;
    found : out std_logic
  );
end entity fo_seq_detect;

architecture rtl of fo_seq_detect is
  type state_t is (S_IDLE, S_1, S_10, S_101, S_1011);
  signal state, next_state : state_t;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        state <= S_IDLE;
      else
        state <= next_state;
      end if;
    end if;
  end process;

  process (all)
  begin
    next_state <= state;
    found      <= '0';
    case state is
      when S_IDLE =>
        if din = '1' then next_state <= S_1; end if;
      when S_1 =>
        if din = '0' then next_state <= S_10; end if;
      when S_10 =>
        if din = '1' then next_state <= S_101; else next_state <= S_IDLE; end if;
      when S_101 =>
        if din = '1' then next_state <= S_1011; else next_state <= S_10; end if;
      when S_1011 =>
        if din = '0' then
          found      <= '1';
          next_state <= S_10;
        else
          next_state <= S_1;
        end if;
    end case;
  end process;
end architecture rtl;
